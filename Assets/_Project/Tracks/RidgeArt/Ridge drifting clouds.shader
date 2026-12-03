Shader "Apex/Ridge Drifting Clouds"
{
    Properties
    {
        [NoScaleOffset] _Banks ("Cloud lobes", 2D) = "white" {}
        [HideInInspector] _CloudTimeOverride ("Wind sample time", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-40" "RenderType"="Transparent" }
        Pass
        {
            Name "Drifting cloud lobes"
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_Banks); SAMPLER(sampler_Banks);
            CBUFFER_START(UnityPerMaterial)
                float _CloudTimeOverride;
            CBUFFER_END
            float4 _ApexRidgeDawn, _ApexRidgeSun;

            struct Input
            {
                float3 center : POSITION;
                float2 corner : TEXCOORD0;
                float4 sizeTile : TEXCOORD1;  // full length, height, depth, atlas tile + optional mirror
                float4 drift : TEXCOORD2;     // horizontal amplitudes, angular velocity, phase
                float4 lobe : TEXCOORD3;      // opacity, heading, vertical amplitude, variation
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Surface
            {
                float4 clip : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 depth : TEXCOORD1;     // centre eye depth, half depth, fog, shear phase
                half4 light : TEXCOORD2;      // ENE scatter, horizontal key direction, sun access, opacity
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Surface Vert(Input v)
            {
                Surface o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float time = _CloudTimeOverride < 0 ? _Time.y : _CloudTimeOverride;
                float s,c;
                sincos(time*v.drift.z+v.drift.w,s,c);
                float3 center = TransformObjectToWorld(v.center)+float3(v.drift.x*s,v.lobe.z*c,v.drift.y*s);
                float3 toEye = GetCameraPositionWS()-center;
                float range = max(.01,length(toEye));
                bool perspective=IsPerspectiveProjection();
                float3 view = perspective ? toEye/range : -GetViewForwardDir();
                float3 right = dot(view.xz,view.xz)>.00001
                    ? normalize(float3(-view.z,0,view.x)) : float3(1,0,0);
                float3 up = cross(right,view);

                // Project the long and short horizontal axes onto the viewing
                // plane. Each crest and trailing wisp retains its world position
                // within the formation when the driver looks across or along it.
                float sa,ca;
                sincos(v.lobe.y,sa,ca);
                float2 along = float2(ca,sa), across = float2(-sa,ca);
                float width = length(float2(dot(right.xz,along)*v.sizeTile.x,dot(right.xz,across)*v.sizeTile.z));
                float height = length(float3(dot(up.xz,along)*v.sizeTile.x,up.y*v.sizeTile.y,dot(up.xz,across)*v.sizeTile.z));
                float thickness = length(float3(dot(view.xz,along)*v.sizeTile.x,view.y*v.sizeTile.y,dot(view.xz,across)*v.sizeTile.z));
                float front = min(.5*thickness,.63*range);
                float3 offset = right*((v.corner.x-.5)*width)+up*((v.corner.y-.5)*height);
                float3 mid = center+offset;
                // Rasterize at the near face for early depth rejection. Get the
                // actual visible portion of the cloud at the mountain silhouette below.
                float3 pos = perspective ? lerp(mid,GetCameraPositionWS(),front/range) : mid+view*front;
                o.clip = TransformWorldToHClip(pos);
                float centerDepth = -TransformWorldToView(mid).z;
                o.depth = float4(centerDepth,max(.3,perspective ? front*centerDepth/range : front),
                                 ComputeFogFactor(TransformWorldToHClip(mid).z),time*.094+v.lobe.w);

                float tile = fmod(v.sizeTile.w,4);
                float2 local = v.corner;
                if(v.sizeTile.w>=4) local.x=1-local.x;
                o.uv = float4((float2(fmod(tile,2),floor(tile*.5))+local)*.5,v.corner);
                float3 sun = _ApexRidgeDawn.x>.5 ? _ApexRidgeSun.xyz : float3(.73,.36,.46);
                float facing = saturate(dot(-view,sun)*.66+.34);
                float sunAccess = smoothstep(-55,245,center.y);
                o.light = half4(facing,dot(right,sun),sunAccess,saturate(v.lobe.x)*smoothstep(12,42,range));
                return o;
            }

            half4 Frag(Surface i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // The four atlas tiles have clear gutters. A small shear
                // within each lobe animates its fringe independently.
                float2 atlasUV=i.uv.xy;
                atlasUV.x += .006 * sin(4*i.uv.w+i.depth.w)
                             * (4*i.uv.w*(1-i.uv.w))*(4*i.uv.z*(1-i.uv.z));
                half4 atlas = SAMPLE_TEXTURE2D(_Banks,sampler_Banks,atlasUV);
                // A second, diffuse layer sits behind the billowing front. Its
                // existing atlas mip fills small holes with thin vapour while
                // broad clear gaps still show the valley behind the formation.
                half4 core = SAMPLE_TEXTURE2D_LOD(_Banks,sampler_Banks,atlasUV,5.2);
                half2 edge = min(i.uv.zw,1-i.uv.zw);
                half veil = core.a*.49h*saturate(min(edge.x,edge.y)*24);
                atlas.rgb=lerp(core.rgb,atlas.rgb,saturate(atlas.a*4));
                atlas.a += (1-atlas.a)*veil;
                clip(atlas.a-.008h);
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.clip));
                float opaque = IsPerspectiveProjection() ? LinearEyeDepth(raw,_ZBufferParams) : LinearDepthToEyeDepth(raw);
                // Avoid a plane-shaped seam at valley walls. Air on the near
                // side of a cloud still scatters when the far side meets rock.
                float chord = i.depth.y*lerp(.2,1.0,atlas.a);
                // A camera without a depth copy can bind either constant
                // texture. Hardware Z still rejects terrain in front of the hull.
                half visible = (raw<=0 || raw>=1) ? 1 : saturate(.5+(opaque-i.depth.x)/(2*chord));
                // Low cloud filaments let the wall behind show through. The
                // denser high bodies can retain an opaque core where lobes overlap.
                half alpha = atlas.a*i.light.w*visible*lerp(.64h,.87h,i.light.z);
                float day = _ApexRidgeDawn.x>.5 ? _ApexRidgeDawn.y : 1;
                float ember = _ApexRidgeDawn.z;
                half sunAccess = lerp(.28h,1.h,i.light.z);
                // The source stores directional transmission in RGB. In linear
                // space the self-shadowed cores lie near .50 and sunlit wisps
                // near .80. Preserve their separation as the sky changes.
                half transmission = smoothstep(.46h,.75h,dot(atlas.rgb,half3(.2126,.7152,.0722)));
                half upper = smoothstep(.13h,.90h,i.uv.w);
                half litSide = saturate(.50h+i.light.y*(i.uv.z-.5h));
                half lit = saturate(.61h*transmission+.29h*upper+.10h*litSide-.19h*atlas.a*(1-upper));
                half3 shade = lerp(half3(.009,.017,.038),half3(.082,.099,.145),day);
                half3 crown = lerp(half3(.066,.091,.133),half3(.75,.68,.63),day);
                half3 colour = lerp(shade,crown,lit)*lerp(.77h,1.h,i.light.z);
                half silver = (1-atlas.a)*(.4h+.6h*upper);
                half forward = i.light.x*i.light.x*i.light.x;
                // High caps intercept the warm sky while the troughs remain
                // blue. Low valley banks receive a much weaker eastern rim.
                colour += half3(.96,.31,.086)*ember*sunAccess*(.19h*litSide*lit+
                          forward*(.08h+.66h*silver+.42h*transmission))*(1-.15h*day);
                return half4(MixFog(colour,i.depth.z),alpha);
            }
            ENDHLSL
        }
    }
}

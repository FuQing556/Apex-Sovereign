Shader "Apex/Valley Sky"
{
    Properties
    {
        [NoScaleOffset] _Panorama ("Cloud ceiling panorama", 2D) = "gray" {}
        [NoScaleOffset] _NightPanorama ("Pre-dawn sky", 2D) = "black" {}
        [NoScaleOffset] _SunrisePanorama ("Cloud undersides at sunrise", 2D) = "gray" {}
        _Rotation ("Horizon rotation", Range(-180,180)) = -118
        _Exposure ("Exposure", Range(.25,2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Panorama); SAMPLER(sampler_Panorama);
            TEXTURE2D(_NightPanorama); SAMPLER(sampler_NightPanorama);
            TEXTURE2D(_SunrisePanorama); SAMPLER(sampler_SunrisePanorama);
            float4 _ApexRidgeDawn, _ApexRidgeSun;
            CBUFFER_START(UnityPerMaterial)
                float _Rotation, _Exposure;
            CBUFFER_END
            struct SkyVertexOutput { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            SkyVertexOutput SkyVertex(float4 position : POSITION)
            {
                SkyVertexOutput o;
                o.positionCS = TransformObjectToHClip(position.xyz);
                o.direction = position.xyz;
                return o;
            }
            half4 SkyFragment(SkyVertexOutput i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float2 uv = float2(frac(atan2(d.x,d.z)/(2*PI) + _Rotation/360), .5 + asin(clamp(d.y,-1,1))/PI);
                // The painted light is registered to the surveyed ENE skyline. An editor
                // left open for hours must show the same dawn as a fresh launch.
                uv.x=frac(uv.x+.0018*_ApexRidgeDawn.y);
                float2 dx=ddx(uv), dy=ddy(uv);
                // A wrapped longitude must select the same mip on both sides of the meridian.
                dx.x-=round(dx.x); dy.x-=round(dy.x);
                // Join the panorama's cloud banks across a small longitude overlap.
                // The second sample reaches exactly the first sample of the next revolution.
                const float overlap=.032;
                uv.x=overlap+(1-overlap)*uv.x;
                dx.x*=1-overlap; dy.x*=1-overlap;
                half3 colour;
                if(_ApexRidgeDawn.x<.5)
                    colour=SAMPLE_TEXTURE2D_GRAD(_Panorama,sampler_Panorama,uv,dx,dy).rgb;
                else
                    colour=SAMPLE_TEXTURE2D_GRAD(_SunrisePanorama,sampler_SunrisePanorama,uv,dx,dy).rgb;
                half3 nightColour=SAMPLE_TEXTURE2D_GRAD(_NightPanorama,sampler_NightPanorama,uv,dx,dy).rgb;
                if(uv.x>1-overlap)
                {
                    float2 adjacent=float2(uv.x-1+overlap,uv.y);
                    half3 next;
                    if(_ApexRidgeDawn.x<.5)
                        next=SAMPLE_TEXTURE2D_GRAD(_Panorama,sampler_Panorama,adjacent,dx,dy).rgb;
                    else
                        next=SAMPLE_TEXTURE2D_GRAD(_SunrisePanorama,sampler_SunrisePanorama,adjacent,dx,dy).rgb;
                    colour=lerp(colour,next,smoothstep(1-overlap,1,uv.x));
                    half3 nightEdge=SAMPLE_TEXTURE2D_GRAD(_NightPanorama,sampler_NightPanorama,adjacent,dx,dy).rgb;
                    nightColour=lerp(nightColour,nightEdge,smoothstep(1-overlap,1,uv.x));
                }
                if(_ApexRidgeDawn.x<.5) return half4(colour*_Exposure,1);
                float daylight=_ApexRidgeDawn.y, ember=_ApexRidgeDawn.z, direct=_ApexRidgeDawn.w;
                float facing=saturate(.5+.5*dot(d.xz,_ApexRidgeSun.xz)/max(.001,length(d.xz)*length(_ApexRidgeSun.xz)));
                float east=pow(facing,lerp(12.0,3.5,daylight));
                float height=d.y-lerp(.16,.29,daylight);
                float risingAir=exp2(-height*height*lerp(27.0,13.0,daylight));
                // Authored red undersides and dark cloud masses retain their detail.
                // The light reaches over the silhouette even while the disk is hidden.
                float cloudEdge=saturate((colour.r-colour.b)*2.6);
                float localRise=ember*east*risingAir;
                float3 night=nightColour*float3(.68,.72,.78)+float3(.0007,.0010,.0016);
                float3 base=lerp(night,colour*(1.08+.14*direct),daylight);
                base+=localRise*(colour*float3(1.20,.58,.34)*(1-.70*daylight)
                                +float3(.23,.046,.012)*(.26+.74*cloudEdge));
                float alignment=saturate(dot(d,_ApexRidgeSun.xyz));
                base+=float3(1,.38,.082)*ember*(.16*pow(alignment,22)+.40*pow(alignment,180));
                float disk=smoothstep(.99991,.999969,alignment);
                base+=float3(3.8,2.00,.69)*disk*direct*(.25+.75*smoothstep(.12,.65,colour.r));
                return half4(base*_Exposure,1);
            }
            ENDHLSL
        }
    }
}

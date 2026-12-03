Shader "Apex/Alpine Ground"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Meadow", 2D) = "white" {}
        [NoScaleOffset] _RockMap ("Exposed schist", 2D) = "gray" {}
        [NoScaleOffset] _CutFace ("Inclined slabs and weathered joints", 2D) = "gray" {}
        [NoScaleOffset] _Canopy ("Conifer canopy", 2D) = "gray" {}
        [NoScaleOffset] _CatchmentMap ("Ridge catchments and outcrops", 2D) = "gray" {}
        [NoScaleOffset] _MassifMap ("Weathered granite and talus", 2D) = "gray" {}
        [NoScaleOffset] _FlowerMeadow ("Alpine flowering groundcover", 2D) = "gray" {}
        _MeadowMetres ("Meadow repeat in metres", Range(1,12)) = 4.8
        _RockMetres ("Rock repeat in metres", Range(2,24)) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _MeadowMetres, _RockMetres;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex GroundVertex
            #pragma fragment GroundFragment
            #pragma target 3.5
            #pragma shader_feature_local_fragment _RIDGE_OUTCROP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Ridge skyline.hlsl"
            #include "Ridge flower meadow.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);
            TEXTURE2D(_CutFace); SAMPLER(sampler_CutFace);
            TEXTURE2D(_Canopy); SAMPLER(sampler_Canopy);
            TEXTURE2D(_CatchmentMap); SAMPLER(sampler_CatchmentMap);
            TEXTURE2D(_MassifMap); SAMPLER(sampler_MassifMap);

            struct GroundInput
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 groundUV : TEXCOORD0;
                float2 horizon : TEXCOORD1;
                float2 rockContact : TEXCOORD2;
                float4 vegetation : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct GroundSurface
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
                float2 horizon : TEXCOORD3;
                half flowers : TEXCOORD4;
                float2 surveyUV : TEXCOORD5;
                float2 rockContact : TEXCOORD6;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            GroundSurface GroundVertex(GroundInput v)
            {
                GroundSurface o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.horizon=v.horizon;
                o.rockContact=v.rockContact;
                o.flowers=saturate(v.vegetation.r-v.vegetation.g);
                // Relief meshes store 0.19 UV units per Blender metre. Survey
                // coordinates therefore survive FBX axis conversion and instancing.
                o.surveyUV=(v.groundUV/.19+1520.0)/3192.0;
                return o;
            }
            float HashCorner(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.11369,.13787));
                q += dot(q, q.yzx + 19.19);
                return frac((q.x + q.y) * q.z);
            }
            float PatchNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t = t*t*(3-2*t);
                return lerp(lerp(HashCorner(cell), HashCorner(cell+float2(1,0)), t.x),
                            lerp(HashCorner(cell+float2(0,1)), HashCorner(cell+1), t.x), t.y);
            }
            float2 RotateRock(float2 v,float2 axis)
            {
                return float2(v.x*axis.x-v.y*axis.y,v.x*axis.y+v.y*axis.x);
            }
            half RockImpression(float2 p,float2 cell,float2 dx,float2 dy)
            {
                float seed=HashCorner(cell);
                float angle=6.2831853*seed;
                float2 axis=float2(cos(angle),sin(angle))*(.73+.46*HashCorner(cell+9));
                float2 origin=float2(seed,HashCorner(cell-5))*.84;
                half3 rock=SAMPLE_TEXTURE2D_GRAD(_MassifMap,sampler_MassifMap,
                    RotateRock(p-cell,axis)+origin,RotateRock(dx,axis),RotateRock(dy,axis)).rgb;
                return dot(rock,half3(.2126,.7152,.0722))-.238;
            }
            half GraniteFace(float2 metre)
            {
                // Barycentric blending with independent orientation at each vertex
                // avoids periodic motifs and prevents a seam where three exposures meet.
                float2 p=metre/64, cell=floor(p), f=frac(p);
                bool lower=f.x+f.y<=1;
                float2 opposite=lower ? float2(0,0) : float2(1,1);
                float3 weight=lower ? float3(1-f.x-f.y,f.x,f.y) : float3(f.x+f.y-1,1-f.y,1-f.x);
                weight=weight*weight*(3-2*weight);
                weight/=max(.001,length(weight));
                float2 dx=ddx(p),dy=ddy(p);
                return dot(weight,float3(RockImpression(p,cell+opposite,dx,dy),
                    RockImpression(p,cell+float2(1,0),dx,dy),RockImpression(p,cell+float2(0,1),dx,dy)));
            }
            half3 NearGround(GroundSurface i, float drainage, float patch, half mineral,
                             float viewDistance, inout half3 n)
            {
                float3 p = i.positionWS;
                float2 meadowUV = p.xz / _MeadowMetres;
                // Above a weathered rock lip only the local meadow's broad
                // colour carries across; blades projected down a cliff stretch.
                #if defined(_RIDGE_OUTCROP)
                    float meadowBias=3.1*smoothstep(.06,.84,i.rockContact.x);
                    half3 meadow=SAMPLE_TEXTURE2D_BIAS(_BaseMap,sampler_BaseMap,meadowUV,meadowBias).rgb;
                #else
                    half3 meadow=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,meadowUV).rgb;
                #endif
                meadow *= lerp(half3(.49,.78,.69),half3(.87,1.07,.84),patch);

                // Project the rock independently from the surface UVs, including the steep faces.
                float3 tex = p / _RockMetres + (drainage-.5)*1.63;
                half3 axis = pow(abs(n), 4);
                axis /= max(dot(axis, half3(1,1,1)), .001);
                half3 rock = SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,tex.zy).rgb*axis.x
                           + SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,tex.xz).rgb*axis.y
                           + SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,tex.xy).rgb*axis.z;
                // A woodland belt follows the lower flanks, interrupted by rock ribs and
                // clearings. It also gives the forest a continuous floor beyond mesh trees.
                float2 canopyUV=float2(.87*p.x+.49*p.z,-.49*p.x+.87*p.z)/168.0;
                half3 canopy=SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,canopyUV+(drainage-.5)*.24).rgb;
                half basin=saturate((.91-i.horizon.y)*1.6);
                half forest=(1-smoothstep(112,242,p.y+(patch-.5)*115))*
                    smoothstep(.20,.52,patch+.18*basin);
                half3 floorTint=lerp(half3(.78,.89,.91),half3(1.04,1.14,.98),drainage);
                // An aerial woodland texture describes the far slope. At the
                // rail the camera sees grass, lichen and grit under the plants.
                half forestDistance=smoothstep(72,185,viewDistance);
                half3 floorColour=lerp(meadow,canopy*floorTint,forest*.93*forestDistance);
                half cliff=1-n.y;
                half exposure=smoothstep(.22,.65,cliff+(patch-.5)*.35-.10*basin);
                exposure=max(exposure,smoothstep(145,265,p.y+patch*56)*smoothstep(.04,.25,cliff));
                // Vertical projections preserve the hanging joints on either side
                // of a spur. Warp slowly so the bedding belongs to the whole slope.
                float2 drift=float2(1.34*drainage,.56*mineral);
                float2 cutX=float2(p.z*.062,p.y*.079+p.z*.005)+drift;
                float2 cutZ=float2(p.x*.058,p.y*.079-p.x*.004)+drift+.37;
                half3 cut=lerp(SAMPLE_TEXTURE2D(_CutFace,sampler_CutFace,cutZ).rgb,
                               SAMPLE_TEXTURE2D(_CutFace,sampler_CutFace,cutX).rgb,
                               axis.x/max(.001,axis.x+axis.z));
                half outcrop=exposure*(1-smoothstep(165,440,viewDistance))*(.58+.33*mineral);
                rock=lerp(rock,cut,outcrop);
                // Recover a small surface relief from the photographed joints.
                // World-space derivatives keep it stable even across FBX tiles
                // with different tangent frames and through changes of projection.
                float relief=.23*dot(cut,float3(.2126,.7152,.0722));
                float3 dx=ddx(p),dy=ddy(p);
                float3 across=cross(dy,n),along=cross(n,dx);
                float det=dot(dx,across);
                float3 slope=(ddx(relief)*across+ddy(relief)*along)*(sign(det)/max(.00001,abs(det)));
                float3 shadedNormal=normalize(n-clamp(slope,-.65,.65)*outcrop);
                rock*=lerp(half3(.63,.70,.78),half3(1.13,1.12,1.06),mineral);
                half wet=(1-smoothstep(.04,.145,abs(drainage+.28*mineral-.66)))*
                         smoothstep(.19,.56,cliff)*(1-smoothstep(145,265,p.y));
                half lichen=smoothstep(.41,.81,mineral+.17*patch)*smoothstep(.18,.60,n.y)*exposure;
                rock*=lerp(half3(1,1,1),half3(.49,.59,.64),wet);
                rock=lerp(rock,rock*half3(.99,1.14,.68)+half3(.016,.024,.004),lichen*.56);
                half3 albedo=lerp(floorColour,rock,exposure);
                albedo=RidgeFlowerMeadow(albedo,p,n,i.flowers,patch);
                n=shadedNormal;
                return albedo;
            }

            half4 GroundFragment(GroundSurface i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 receiver=i.positionWS;
                // Inset shelves carry the height of their face over the ground.
                // Evaluate its colour at the underlying hillside, with that
                // hillside's interpolated normal, even in the editor scene view.
                #if defined(_RIDGE_OUTCROP)
                    i.positionWS.y-=i.rockContact.x;
                #endif
                float3 p=i.positionWS;
                half3 n=normalize(i.normalWS);
                float viewDistance=distance(GetCameraPositionWS(),receiver);
                float drainage=PatchNoise(p.xz*.0068+float2(2.7,8.3));
                float patch=.52*PatchNoise(p.xz*.027+drainage*2.7)+.29*drainage+.19*PatchNoise(p.xz*.092+17);
                half mineral=PatchNoise(float2(.030*p.x+.017*p.y,.025*p.z-.018*p.y)+drainage*3.8);
                // Each forest pocket, talus fan and outcrop has one location on
                // the 3.192 km survey. Distant faces never repeat a tile.
                half3 albedo=SAMPLE_TEXTURE2D(_CatchmentMap,sampler_CatchmentMap,i.surveyUV).rgb;
                // The overhead survey describes where the outcrop sits. Its
                // fissures need vertical projection on steep escarpments.
                half cliffWeight=smoothstep(.13,.53,1-n.y)*smoothstep(55,125,viewDistance)*
                    (1-smoothstep(630,1120,viewDistance));
                if(cliffWeight>.001)
                {
                    half leafy=smoothstep(1.12,1.37,albedo.g/max(.015,(albedo.r+albedo.b)*.5));
                    half side=smoothstep(.21,.79,abs(n.x)/max(.001,abs(n.x)+abs(n.z)));
                    half grain=lerp(GraniteFace(float2(p.x,p.y-p.x*.23)),
                                    GraniteFace(float2(-p.z,p.y+p.z*.18)),side);
                    albedo*=lerp(1,clamp(.95+grain*3.9,.30,2.05),cliffWeight*(1-.81*leafy));
                }
                if(viewDistance<198)
                {
                    half3 nearNormal=n;
                    half3 detail=NearGround(i,drainage,patch,mineral,viewDistance,nearNormal);
                    half farWeight=smoothstep(83,198,viewDistance);
                    albedo=lerp(detail,albedo,farWeight);
                    n=normalize(lerp(nearNormal,n,farWeight));
                }
                // Snow lingers on high, sheltered ledges; steep rock ribs stay bare.
                half snow=smoothstep(230,348,p.y+(patch-.5)*94-n.x*22)
                    *smoothstep(.51,.93,n.y+.18*(mineral-.5)+.14*(patch-.5));
                albedo=lerp(albedo,half3(.71,.77,.80)*lerp(.72,1.02,patch),snow);
                #if defined(_RIDGE_OUTCROP)
                {
                    half exposed=smoothstep(.06,.84,i.rockContact.x);
                    half split=saturate(-i.rockContact.y-1);
                    float3 face=SafeNormalize(cross(ddy(receiver),ddx(receiver)));
                    if(dot(face,n)<0)face=-face;
                    float3 weights=pow(abs(face),4);
                    weights/=max(.001,dot(weights,float3(1,1,1)));
                    float3 detailUV=receiver*.41;
                    half3 stone=weights.x*SAMPLE_TEXTURE2D(_CutFace,sampler_CutFace,detailUV.zy).rgb
                              +weights.y*SAMPLE_TEXTURE2D(_CutFace,sampler_CutFace,detailUV.xz).rgb
                              +weights.z*SAMPLE_TEXTURE2D(_CutFace,sampler_CutFace,detailUV.xy).rgb;
                    half grain=dot(stone,half3(.2126,.7152,.0722));
                    half localValue=dot(albedo,half3(.2126,.7152,.0722));
                    half3 weathered=lerp(albedo,localValue.xxx,.42+.13*split);
                    // Worn ledges keep the bank's value. Short fractures and
                    // mineral flecks give the exposed face depth at close range.
                    float2 bedding=float2(receiver.x*.53+receiver.z*.24,
                                          receiver.y*1.7+receiver.x*.18-receiver.z*.23);
                    half seam=PatchNoise(bedding+drainage*1.4);
                    half fracture=1-smoothstep(.022h,.10h,abs(seam-.48h));
                    half close=1-smoothstep(35,115,viewDistance);
                    half relief=clamp((grain+.043h)/.204h,.53h,1.57h);
                    weathered*=lerp(clamp(.84h+grain*.60h,.87h,1.16h),
                                    relief*(1-.22h*fracture),close)*(1-.10h*split);
                    albedo=lerp(albedo,weathered,exposed);
                    n=normalize(lerp(n,face,exposed*(.23+.04*split)));
                }
                #endif
                Light sun = GetMainLight(TransformWorldToShadowCoord(receiver), receiver, half4(1,1,1,1));
                half2 visibility=RidgeSkyVisibility(i.horizon);
                half3 lighting = SampleSH(n)*visibility.x +
                    sun.color*(saturate(dot(n,sun.direction))*sun.shadowAttenuation*visibility.y);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=(InputData)0;
                    inputData.positionWS=receiver;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                    uint lightCount=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp=GetAdditionalLight(lightIndex,receiver);
                        lighting+=lamp.color*(lamp.distanceAttenuation*saturate(dot(n,lamp.direction)));
                    LIGHT_LOOP_END
                #endif
                half3 result=MixFog(albedo*lighting,i.fog);
                half coldAir=(1-smoothstep(-112,-25,p.y+(patch-.5)*28))
                    *smoothstep(100,490,distance(GetCameraPositionWS(),p));
                result=lerp(result,unity_FogColor.rgb,coldAir*.40);
                return half4(RidgeMountainAir(result,receiver,n,i.horizon),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}

Shader "Apex/Alpine Ground"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Meadow", 2D) = "white" {}
        [NoScaleOffset] _RockMap ("Exposed schist", 2D) = "gray" {}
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
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);

            struct GroundInput
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct GroundSurface
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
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
            half4 GroundFragment(GroundSurface i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.positionWS;
                half3 n = normalize(i.normalWS);
                float patch = .69*PatchNoise(p.xz*.023) + .31*PatchNoise(p.xz*.067+17.0);
                float2 meadowUV = p.xz / _MeadowMetres;
                half3 meadow = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, meadowUV).rgb;
                meadow *= lerp(half3(.79, .88, .73), half3(1.17, 1.05, .93), patch);

                // Project the rock independently from the surface UVs, including the steep faces.
                float3 tex = p / _RockMetres;
                half3 axis = pow(abs(n), 4);
                axis /= max(dot(axis, half3(1,1,1)), .001);
                half3 rock = SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,tex.zy).rgb*axis.x
                           + SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,tex.xz).rgb*axis.y
                           + SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,tex.xy).rgb*axis.z;
                half exposure = smoothstep(.066, .31, 1 - n.y + (patch-.5)*.22);
                half3 albedo = lerp(meadow, rock, exposure);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(p));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(p);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half3 lighting = SampleSH(n) + sun.color * (saturate(dot(n,sun.direction))*sun.shadowAttenuation);
                return half4(MixFog(albedo * lighting, i.fog), 1);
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

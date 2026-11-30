Shader "Apex/Ridge Circuit Asphalt" {
    Properties {
        _BaseMap ("Compacted aggregate", 2D) = "gray" {}
        [Normal] _BumpMap ("Aggregate grain", 2D) = "bump" {}
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            struct Vertex { float3 pos:POSITION; float3 normal:NORMAL; float2 road:TEXCOORD1; };
            struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 road:TEXCOORD2; half fog:TEXCOORD3; float4 shadow:TEXCOORD4; };
            Varyings Vert(Vertex v){
                Varyings o; VertexPositionInputs p=GetVertexPositionInputs(v.pos);
                o.clip=p.positionCS;o.world=p.positionWS;o.normal=TransformObjectToWorldNormal(v.normal);
                o.road=v.road;o.fog=ComputeFogFactor(o.clip.z);o.shadow=GetShadowCoord(p);return o;
            }
            half4 Frag(Varyings i):SV_Target{
                float2 world=i.world.xz;
                half3 grain=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,world*1.35).rgb;
                // A second, rotated sample varies binder colour over metres instead of making stones larger.
                float2 rotated=float2(.8*world.x-.6*world.y,.6*world.x+.8*world.y);
                half binder=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,rotated*.047).g;
                float fromRacingLine=i.road.x+.32*sin(world.x*.10+world.y*.061);
                half rubber=exp2(-fromRacingLine*fromRacingLine*.095);
                float wheel=abs(fromRacingLine)-.83;
                half polish=exp2(-wheel*wheel*2.9);
                half shoulder=smoothstep(.72,.98,abs(i.road.y));
                half3 albedo=(grain*.62+.035)*(.76+binder*2.0);
                albedo*=1-.36*rubber-.09*polish;
                albedo=lerp(albedo,albedo*half3(1.21,1.13,1.03),shoulder);
                float2 bump=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,world*1.35)).xy;
                half3 n=normalize(i.normal+float3(bump.x,0,bump.y)*(.18-.07*polish));
                Light sun=GetMainLight(i.shadow);
                half direct=saturate(dot(n,sun.direction))*sun.shadowAttenuation;
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 halfway=SafeNormalize(sun.direction+view);
                half glint=pow(saturate(dot(n,halfway)),lerp(28,75,polish));
                half3 lit=albedo*(max(SampleSH(n),0)+sun.color*direct);
                lit+=sun.color*(.014+.049*polish)*glint*sun.shadowAttenuation;
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

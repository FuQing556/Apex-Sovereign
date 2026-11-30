Shader "Apex/Marina Road Paint" {
    Properties { [MainTexture] _MainTex ("Paint mask", 2D) = "white" {} }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Pass {
            ZWrite Off
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MarinaLighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct In { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Out { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; half3 color:COLOR; };
            Out Vert(In v) {
                Out o; o.world=TransformObjectToWorld(v.positionOS.xyz);
                o.clip=TransformWorldToHClip(o.world); o.uv=v.uv; o.color=v.color.rgb;
                return o;
            }
            half4 Frag(Out i):SV_Target {
                half mask=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a;
                float2 grainUV=i.world.xz*18;
                float close=1-saturate(max(fwidth(grainUV.x),fwidth(grainUV.y)));
                half grain=frac(sin(dot(floor(grainUV),float2(12.99,78.21)))*4375.53);
                float3 ink=MarinaLinear(i.color);
                float3 spill=MarinaSpill(i.world.xz);
                ink*=(float3(.26,.33,.46)+spill*.63+ApexHeadlight(i.world,float3(0,1,0)))*(.88+.11*close*(grain-.5));
                half4 result=MarinaOutput(ink,i.world);
                result.a=mask*.94h;
                return result;
            }
            ENDHLSL
        }
    }
}

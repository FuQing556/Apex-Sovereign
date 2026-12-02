Shader "Apex/Marina Painted Masonry" {
    Properties {
        [NoScaleOffset] _Paint ("Wall pigment", 2D) = "gray" {}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MarinaLighting.hlsl"
            TEXTURE2D(_Paint); SAMPLER(sampler_Paint);
            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 uv : TEXCOORD2; };
            Varyings Vert(Attributes v) {
                Varyings o;
                o.world=TransformObjectToWorld(v.positionOS);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.uv=v.uv;
                return o;
            }
            // Two shielded fixtures sit 0.36 m off the gable. Their beams open
            // out down the plaster; deep colours remain absorptive under them.
            float WallWash(float2 uv, float lampU) {
                float below=1.08-uv.y;
                float side=(uv.x-lampU)*2.0;
                float footprint=.10+below*.73;
                return exp2(-1.55*side*side/(footprint*footprint))/(1.0+2.8*below*below);
            }
            half4 Frag(Varyings i) : SV_Target {
                float3 pigment=SAMPLE_TEXTURE2D(_Paint,sampler_Paint,i.uv).rgb;
                #if defined(UNITY_COLORSPACE_GAMMA)
                pigment=SRGBToLinear(pigment);
                #endif
                float wash=WallWash(i.uv,.24)+WallWash(i.uv,.76);
                float3 diffuse=float3(.15,.18,.23)+float3(.88,.77,.58)*wash;
                diffuse+=MarinaSpill(i.world.xz)*.30+ApexHeadlight(i.world,normalize(i.normal))*.55;
                return MarinaOutput(pigment*diffuse,i.world);
            }
            ENDHLSL
        }
        UsePass "Apex/Marina District/CityDepth"
        UsePass "Apex/Marina District/CityDepthNormals"
    }
}

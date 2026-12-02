Shader "Apex/Marina Festival Wall" {
    Properties {
        [NoScaleOffset] _Artwork ("Festival commissions", 2D)="black" {}
        _Program ("Campaign plate", Float)=0
        _Aspect ("Panel aspect",Float)=1
        _Width ("Panel width in metres",Float)=30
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
            #include "MarinaFestivalCampaign.hlsl"
            TEXTURE2D(_Artwork); SAMPLER(sampler_Artwork);
            CBUFFER_START(UnityPerMaterial)
                float _Program,_Aspect,_Width;
            CBUFFER_END
            struct In { float3 pos:POSITION; float2 uv:TEXCOORD0; };
            struct Out { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; float3 world:TEXCOORD1; };
            Out Vert(In i){
                Out o;o.world=TransformObjectToWorld(i.pos);o.clip=TransformWorldToHClip(o.world);o.uv=i.uv;return o;
            }
            half4 Frag(Out i):SV_Target {
                float2 st=MarinaFestivalUV(i.uv,_Program,_Aspect,_Time.y);
                float3 pixels=SAMPLE_TEXTURE2D(_Artwork,sampler_Artwork,st).rgb;
                float3 light=MarinaFestivalEmission(pixels,i.uv,_Program,_Time.y);
                // At racing distances individual diodes are subpixel. Only the
                // narrow seams between 2.4 m LED cabinets can still resolve.
                float2 grid=i.uv*round(float2(_Width,_Width/_Aspect)/2.4);
                float2 footprint=max(fwidth(grid),.0001);
                float2 joint=saturate((.009-abs(frac(grid+.5)-.5))/footprint+.5)
                    *(1-smoothstep(.055,.19,footprint));
                light*=1-.25*max(joint.x,joint.y);
                return MarinaOutput(light+float3(.003,.004,.008),i.world);
            }
            ENDHLSL
        }
        UsePass "Apex/Marina District/CityDepth"
        UsePass "Apex/Marina District/CityDepthNormals"
    }
}

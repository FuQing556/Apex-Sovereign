Shader "Apex/Marina Palm" {
    Properties { _Leaf ("Palm frond",2D)="white" {} }
    SubShader {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MarinaLighting.hlsl"
            TEXTURE2D(_Leaf); SAMPLER(sampler_Leaf);
            struct In {float3 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;half4 ink:COLOR;};
            struct Out {float4 clip:SV_POSITION;float3 p:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;half3 ink:COLOR;};
            Out Vert(In v){
                Out o;o.p=TransformObjectToWorld(v.pos);
                float wave=sin(_Time.y*.87+dot(o.p.xz,float2(.16,.107)));
                o.p.x+=wave*.10*v.uv.y*v.uv.y;
                o.p.y+=sin(_Time.y*1.2+o.p.z*.27)*.06*v.uv.y;
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(v.normal);o.uv=v.uv;o.ink=v.ink.rgb;return o;
            }
            half4 Frag(Out i):SV_Target {
                half4 leaf=SAMPLE_TEXTURE2D(_Leaf,sampler_Leaf,i.uv);
                clip(leaf.a-.30);
                #if defined(UNITY_COLORSPACE_GAMMA)
                leaf.rgb=SRGBToLinear(leaf.rgb);
                #endif
                float3 n=normalize(i.n);
                float3 view=GetWorldSpaceNormalizeViewDir(i.p);
                float glint=pow(1-saturate(abs(dot(n,view))),3);
                float3 spill=MarinaSpill(i.p.xz);
                float3 colour=leaf.rgb*i.ink*(float3(.42,.55,.66)+spill*1.4+ApexHeadlight(i.p,n));
                colour+=glint*(float3(.018,.038,.05)+spill*.12);
                return MarinaOutput(colour,i.p);
            }
            ENDHLSL
        }
    }
}

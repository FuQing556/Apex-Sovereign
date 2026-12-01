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
                // Broad gusts travel along the promenade. Individual pinnae twist
                // inside that slower bend; the socket at the trunk stays fixed.
                float2 wind=float2(.86,-.51);
                float phase=dot(o.p.xz,wind);
                float gust=.54*sin(_Time.y*1.19-phase*.085)+.27*sin(_Time.y*.66-phase*.052);
                float lengthWeight=v.uv.y*v.uv.y;
                float tip=sin(_Time.y*2.95+phase*.72+o.p.y*.41);
                float strength=.63+.68*_MarinaRainAmount;
                o.p.xz+=wind*lengthWeight*strength*(.21+gust+.12*tip);
                o.p.y+=lengthWeight*strength*(.24*gust+.11*tip*(2*v.uv.x-1));
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.n.xz-=wind*lengthWeight*strength*(.14*gust+.09*tip);
                o.uv=v.uv;o.ink=v.ink.rgb;return o;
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

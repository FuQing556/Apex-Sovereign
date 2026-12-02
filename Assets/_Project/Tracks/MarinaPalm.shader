Shader "Apex/Marina Palm" {
    Properties { _Leaf ("Palm frond",2D)="white" {} }
    SubShader {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MarinaLighting.hlsl"
            TEXTURE2D(_Leaf); SAMPLER(sampler_Leaf);
            struct In {float3 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;half4 ink:COLOR;};
            struct Out {float4 clip:SV_POSITION;float3 p:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;half3 ink:COLOR;};
            Out Vert(In v){
                Out o;o.p=TransformObjectToWorld(v.pos);
                // Broad gusts travel along the promenade. Individual pinnae twist
                // inside that slower bend; the socket at the trunk stays fixed.
                float2 wind=float2(.876,-.481);
                float phase=dot(o.p.xz,wind);
                float lengthWeight=v.uv.y*(.45+.55*v.uv.y);
                float gust=.73*sin(_Time.y*2.05-phase*.11-v.uv.y*.7)
                           +.25*sin(_Time.y*.89-phase*.052);
                float tip=sin(_Time.y*3.7+phase*.64+o.p.y*.42);
                float strength=1.10+.50*_MarinaRainAmount;
                o.p.xz+=wind*lengthWeight*strength*(.19+gust+.10*tip);
                o.p.y+=lengthWeight*strength*(.43*gust+.14*tip*(2*v.uv.x-1));
                o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.n.xz-=wind*lengthWeight*strength*(.23*gust+.10*tip);
                o.uv=v.uv;o.ink=v.ink.rgb;return o;
            }
            half4 ReadLeaf(float2 uv){
                half4 leaf=SAMPLE_TEXTURE2D(_Leaf,sampler_Leaf,uv);
                clip(leaf.a-.30);return leaf;
            }
        ENDHLSL
        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            half4 Frag(Out i):SV_Target {
                half4 leaf=ReadLeaf(i.uv);
                #if defined(UNITY_COLORSPACE_GAMMA)
                leaf.rgb=SRGBToLinear(leaf.rgb);
                #endif
                float3 n=normalize(i.n);
                float3 view=GetWorldSpaceNormalizeViewDir(i.p);
                float glint=pow(1-saturate(abs(dot(n,view))),3);
                float3 spill=MarinaSpill(i.p.xz);
                float3 colour=leaf.rgb*i.ink*(float3(.42,.55,.66)+spill*1.4+ApexHeadlight(i.p,n));
                // Light scattered through the thin blade is strongest on a
                // skylit bend; the opposite blades still fall into silhouette.
                float skyWrap=saturate(.5+.5*dot(n,float3(-.52,.72,-.46)));
                colour+=leaf.rgb*i.ink*(skyWrap*skyWrap)*(float3(.22,.35,.39)+.80*spill);
                colour+=glint*(float3(.018,.038,.05)+spill*.12);
                return MarinaOutput(colour,i.p);
            }
            ENDHLSL
        }
        Pass {
            Name "LeafDepth"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Depth
            half4 Depth(Out i):SV_Target { ReadLeaf(i.uv);return 0; }
            ENDHLSL
        }
        Pass {
            Name "LeafNormals"
            Tags {"LightMode"="DepthNormalsOnly"}
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "MarinaDepth.hlsl"
            MarinaDepthOutput Normals(Out i){ReadLeaf(i.uv);return MarinaNormalOutput(i.n);}
            ENDHLSL
        }
    }
}

Shader "Apex/Ridge Soaring Birds" {
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _FlightPosition[12],_FlightHeading[12];
            struct In {float3 pos:POSITION;float2 wing:TEXCOORD0;};
            struct Out {float4 clip:SV_POSITION;half shade:TEXCOORD0;float fog:TEXCOORD1;};
            Out Vert(In v){
                Out o;
                int bird=(int)(v.wing.y+.5);
                float4 flight=_FlightPosition[bird],direction=_FlightHeading[bird];
                float3 forward=direction.xyz;
                float3 right=normalize(cross(float3(0,1,0),forward)),up=cross(forward,right);
                float t=_Time.y,style=flight.w;
                float bout=smoothstep(.18,.78,sin(t*(.68+.08*style)+style*1.9));
                float beat=bout*sin(t*(13.6+.81*style)+style*3);
                float3 p=v.pos;
                p.y+=v.wing.x*(.08+beat*.46)-p.x*direction.w;
                o.clip=TransformObjectToHClip(flight.xyz+p.x*right+p.y*up+p.z*forward);
                o.shade=saturate(.45+p.y*.65+v.wing.x*.14);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Out i):SV_Target{
                half3 col=lerp(half3(.033,.043,.05),half3(.15,.144,.131),i.shade);
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}

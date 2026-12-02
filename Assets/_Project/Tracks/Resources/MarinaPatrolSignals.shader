Shader "Apex/Marina Patrol Signals" {
    Properties { [HideInInspector] _PatrolLampGain("Searchlight exposure", Float)=0 }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-14" "RenderType"="Transparent" "DisableBatching"="True"}
        Pass {
            Cull Off ZWrite Off ZTest LEqual Blend One One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _PatrolLampGain;
            CBUFFER_END
            float _MarinaRainAmount;
            struct In {float3 centre:POSITION; float2 corner:TEXCOORD0; float2 optic:TEXCOORD1; half4 ink:COLOR;};
            struct Out {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;float2 optic:TEXCOORD1;half4 tint:COLOR;};
            Out Vert(In v){
                Out o;
                float3 centre=TransformObjectToWorld(v.centre);
                float distanceM=length(centre-GetCameraPositionWS());
                if(v.optic.x<0){
                    float3 tip=v.centre+float3(v.corner.x,0,v.corner.y)*-v.optic.x;
                    o.clip=TransformObjectToHClip(tip);
                }else{
                    float3 view=TransformWorldToView(centre);
                    view.xy+=v.corner*max(v.optic.x,-view.z*.0038);
                    o.clip=mul(UNITY_MATRIX_P,float4(view,1));
                }
                o.uv=v.corner;o.optic=v.optic;
                o.tint=half4(SRGBToLinear(v.ink.rgb),1-smoothstep(225,395,distanceM));
                return o;
            }
            half4 Frag(Out i):SV_Target {
                float rr=dot(i.uv,i.uv);
                float power;
                if(i.optic.x<0){
                    float angle=_Time.y*21*i.optic.y;
                    float blade=dot(i.uv,float2(cos(angle),sin(angle)));
                    float disc=(1-smoothstep(.66,1,rr))*smoothstep(.015,.16,rr);
                    power=disc*(.044+.21*exp2(-24*blade*blade));
                }else{
                    float blink=lerp(.75,1.15,smoothstep(.73,.93,cos(_Time.y*3.4+i.optic.y)));
                    power=(3.9*exp2(-65*rr)+.52*exp2(-15*rr)+(.073+.049*_MarinaRainAmount)*exp2(-4.5*rr))*
                          (1-smoothstep(.67,1,rr))*(i.optic.y==0?_PatrolLampGain:blink);
                }
                return half4(i.tint.rgb*power*i.tint.a,0);
            }
            ENDHLSL
        }
    }
}

Shader "Apex/Ridge Cloud Banks" {
    Properties { [NoScaleOffset] _Banks("Light-scattered cloud banks",2D)="white"{} }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-40"}
        Pass {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Banks); SAMPLER(sampler_Banks);
            float4 _ApexRidgeDawn, _ApexRidgeSun;
            struct In {float3 center:POSITION;float2 uv:TEXCOORD0;float4 bank:TEXCOORD1;};
            struct Out {float4 clip:SV_POSITION;float2 uv:TEXCOORD0;float fog:TEXCOORD1;float3 scatter:TEXCOORD2;};
            Out Vert(In v){
                Out o;
                float phase=v.bank.w+_Time.y*.032;
                float3 center=TransformObjectToWorld(v.center)+float3(24*sin(phase),2.3*sin(phase*.81),11*sin(phase+.4));
                float3 eye=GetCameraPositionWS()-center;
                float3 view=normalize(eye);
                float horizontal=max(.001,length(eye.xz));
                float3 right=horizontal>.01?float3(-eye.z,0,eye.x)/horizontal:float3(1,0,0);
                float3 up=normalize(cross(right,view));
                float3 pos=center+right*((v.uv.x-.5)*v.bank.x);
                pos+=up*((v.uv.y-.5)*lerp(v.bank.y,v.bank.x*.45,abs(view.y)));
                o.clip=TransformWorldToHClip(pos);
                o.uv=(v.uv+float2(fmod(v.bank.z,2),floor(v.bank.z*.5)))*.5;
                o.fog=ComputeFogFactor(o.clip.z);
                o.scatter=float3(saturate(dot(-view,_ApexRidgeSun.xyz)*.55+.45),smoothstep(-45,125,center.y),abs(view.y));
                return o;
            }
            half4 Frag(Out i):SV_Target{
                half4 c=SAMPLE_TEXTURE2D(_Banks,sampler_Banks,i.uv);
                half3 tint=lerp(half3(.092,.13,.21),half3(.66,.52,.55),_ApexRidgeDawn.y);
                half sunrise=pow(i.scatter.x,3)*lerp(.32,1,i.scatter.y);
                tint+=_ApexRidgeDawn.z*sunrise*half3(.60,.19,.063);
                // Valley fog lies in mountain shadow. A steep viewing ray crosses
                // less of the shallow layer than a driver's line of sight along it.
                half valley=1-i.scatter.y;
                tint*=lerp(half3(1,1,1),half3(.62,.72,.84),valley);
                half opacity=.78h*(1-(.24h+.48h*valley)*smoothstep(.20h,.85h,i.scatter.z));
                return half4(MixFog(c.rgb*lerp(half3(1,1,1),tint,_ApexRidgeDawn.x),i.fog),c.a*opacity);
            }
            ENDHLSL
        }
    }
}

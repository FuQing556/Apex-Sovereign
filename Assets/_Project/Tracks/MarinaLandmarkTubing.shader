Shader "Apex/Marina Landmark Tubing" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass {
            Blend One One
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma shader_feature_local_vertex _ MARINA_FLYER
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #if defined(MARINA_FLYER)
            #include "MarinaFlyerMotion.hlsl"
            #endif
            struct Source { float4 pos:POSITION; float3 along:NORMAL; float4 ink:COLOR; float2 width:TEXCOORD0; float2 style:TEXCOORD1;
                #if defined(MARINA_FLYER)
                float4 wheel:TEXCOORD3;
                #endif
            };
            struct Projected { float4 clip:SV_POSITION; float edge:TEXCOORD0; float3 style:TEXCOORD1; half3 ink:COLOR; };
            Projected Vert(Source v){
                Projected o;
                #if defined(MARINA_FLYER)
                MarinaFlyerPose(v.pos.xyz,v.along,v.wheel);
                #endif
                float3 centre=TransformWorldToView(TransformObjectToWorld(v.pos.xyz));
                float3 axis=mul((float3x3)UNITY_MATRIX_V,TransformObjectToWorldDir(v.along));
                float2 screenDir=axis.xy+centre.xy*axis.z/max(-centre.z,.1);
                float2 side=float2(-screenDir.y,screenDir.x)*rsqrt(max(dot(screenDir,screenDir),.00001));
                float pixelSize=max(.001,2*abs(centre.z)/(max(1,_ScreenParams.y)*abs(UNITY_MATRIX_P._m11)));
                float core=max(v.width.y,pixelSize*.50);
                centre.xy+=side*(v.width.x*core*8);
                centre.z+=v.width.y*1.35;
                o.clip=mul(UNITY_MATRIX_P,float4(centre,1));
                o.edge=v.width.x;
                o.style=float3(v.style.y*min(1,v.width.y/(pixelSize*.5)),exp(-abs(centre.z)*.00082),v.style.x);
                o.ink=SRGBToLinear(v.ink.rgb);
                return o;
            }
            half4 Frag(Projected i):SV_Target{
                float x=abs(i.edge)*8;
                float core=exp2(-x*x*2.15);
                float scatter=.29*exp2(-x*x*.32)+.072*exp2(-x*x*.075);
                // Quiet continuous dimmer chase. The dark interval never extinguishes a landmark.
                float dimmer=.92+.08*cos(i.style.z*6.28318-_Time.y*.29);
                half3 glow=(i.ink*(core+scatter)+half3(.20,.23,.25)*core)*i.style.x*i.style.y*dimmer;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    glow=LinearToSRGB(glow);
                #endif
                return half4(glow,0);
            }
            ENDHLSL
        }
    }
}

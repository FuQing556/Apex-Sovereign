Shader "Apex/Marina Signal Lights" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass {
            Blend One One
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MarinaSignalPulse.hlsl"
            struct Attributes { float4 position:POSITION; float3 axis:NORMAL; float4 shape:TEXCOORD0; float4 timing:TEXCOORD1; float4 ink:COLOR; };
            struct Varyings { float4 pos:SV_POSITION; float2 disc:TEXCOORD0; half3 light:COLOR; };
            Varyings Vert(Attributes v){
                Varyings o;
                float3 centre=TransformObjectToWorld(v.position.xyz);
                float3 toEye=GetCameraPositionWS()-centre;
                float distanceToEye=length(toEye);
                float3 axis=TransformObjectToWorldDir(v.axis);
                float facing=dot(toEye.xz*rsqrt(max(dot(toEye.xz,toEye.xz),.0001)),normalize(axis.xz));
                float sector=smoothstep(v.shape.w-.012,v.shape.w+.012,facing);
                float level=MarinaSignalPulse(_Time.y,v.timing.x,v.timing.y,v.timing.z);
                o.pos=TransformWorldToHClip(centre);
                // Preserve angular size across render scales. A navigation lamp needs
                // a readable core even when its physical lens projects to half a pixel.
                float pixelRadius=.5*_ScaledScreenParams.y*UNITY_MATRIX_P._m11*v.shape.z/max(.01,o.pos.w);
                float prominence=max(.3,v.timing.w);
                float pixelScale=clamp(_ScaledScreenParams.y/720.,.65,2.5);
                float discRadius=clamp(max(pixelRadius*4.2,(1.6+5.3*prominence)*pixelScale),1.4,58.0*pixelScale);
                o.pos.xy+=v.shape.xy*(discRadius*2/_ScaledScreenParams.xy)*o.pos.w;
                o.disc=v.shape.xy;
                float fade=1-smoothstep(800,1920,distanceToEye);
                o.light=v.ink.rgb*sector*level*fade*lerp(.55,1.25,saturate(prominence*.82))*lerp(.85,1,saturate(pixelRadius));
                return o;
            }
            half4 Frag(Varyings i):SV_Target{
                float rr=dot(i.disc,i.disc);
                float glint=6.6*exp2(-32*rr)+.80*exp2(-8.1*rr)+.095*exp2(-2.8*rr);
                return half4(i.light*glint*saturate(1-rr),0);
            }
            ENDHLSL
        }
    }
}

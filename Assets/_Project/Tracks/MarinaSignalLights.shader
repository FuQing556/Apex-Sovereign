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
            struct Attributes { float4 position:POSITION; float3 axis:NORMAL; float4 shape:TEXCOORD0; float3 timing:TEXCOORD1; float4 ink:COLOR; };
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
                // A subpixel lens keeps its optical glint without becoming a large orb.
                float pixelRadius=.5*_ScaledScreenParams.y*UNITY_MATRIX_P._m11*v.shape.z/max(.01,o.pos.w);
                float discRadius=clamp(pixelRadius*3.5,3.6,48.0);
                o.pos.xy+=v.shape.xy*(discRadius*2/_ScaledScreenParams.xy)*o.pos.w;
                o.disc=v.shape.xy;
                float fade=1-smoothstep(650,1800,distanceToEye);
                o.light=v.ink.rgb*sector*level*fade*lerp(.68,1,saturate(pixelRadius));
                return o;
            }
            half4 Frag(Varyings i):SV_Target{
                float rr=dot(i.disc,i.disc);
                float glint=3.6*exp2(-38*rr)+.52*exp2(-9*rr);
                return half4(i.light*glint*saturate(1-rr),0);
            }
            ENDHLSL
        }
    }
}

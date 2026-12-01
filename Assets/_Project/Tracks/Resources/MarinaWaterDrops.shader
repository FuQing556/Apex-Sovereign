Shader "Apex/Marina Water Drops" {
    SubShader {
        Tags {"Queue"="Transparent-1" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../MarinaRainLight.hlsl"
            float _RainRipple, _RainSoftDepth, _RainRoadHeight;
            struct Attributes {float3 position:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0;};
            struct Varyings {
                float4 clip:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0;
                half2 impact:TEXCOORD1; float2 depthHeight:TEXCOORD2; half2 axis:TEXCOORD3; float2 mistUV:TEXCOORD4;
            };
            Varyings Vert(Attributes v) {
                Varyings o;
                float3 p=TransformObjectToWorld(v.position);
                o.clip=TransformWorldToHClip(p);
                o.color=half4(RainDisplay(RainRadiance(p)*lerp(.87,1.18,_RainRipple)),v.color.a);
                o.uv=2*v.uv-1;
                o.impact=v.color.rg;
                sincos(v.color.g*6.283185,o.axis.y,o.axis.x);
                o.depthHeight=float2(-TransformWorldToView(p).z,p.y-_RainRoadHeight);
                o.mistUV=float2(dot(p.xz,float2(.53,.28)),dot(p.xz,float2(-.39,.75)))+_Time.y*float2(-.36,.22)+p.y*float2(.51,-.37);
                return o;
            }
            half4 Frag(Varyings i):SV_Target {
                float alpha;
                if (_RainRipple>.5) {
                    float r=length(i.uv);
                    float ring=1-smoothstep(.055,.23,abs(r-.70));
                    float crescent=.07+.93*saturate(dot(i.uv,i.axis)*1.6+.35);
                    float crown=1-smoothstep(.045,.37,r);
                    crown+=.48*(1-smoothstep(.025,.16,length(i.uv-i.axis*.45)));
                    alpha=lerp(crown,ring*crescent+.35*crown,i.impact.x);
                } else {
                    // Wisps from adjacent wheels pass through the same moving
                    // pockets of air. Overlap never fills all the gaps evenly.
                    float n=MarinaNoise(i.mistUV);
                    float bend=(.26*i.axis.x+.48*(n-.5))*(1-i.uv.y*i.uv.y);
                    float across=1-smoothstep(.04,.96,abs(i.uv.x+bend));
                    float along=smoothstep(-1,-.32,i.uv.y)*(1-smoothstep(.16,1,i.uv.y));
                    float veil=across*along*(.15+.44*smoothstep(.20,.81,n));
                    alpha=veil*smoothstep(.005,.18,i.depthHeight.y);
                    if(_RainSoftDepth>.5){
                        clip(alpha*i.color.a-.002);
                        float depth=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.clip));
                        float room=LinearEyeDepth(depth,_ZBufferParams)-i.depthHeight.x;
                        alpha*=smoothstep(0,.47,room);
                    }
                }
                return half4(i.color.rgb,i.color.a*alpha);
            }
            ENDHLSL
        }
    }
}

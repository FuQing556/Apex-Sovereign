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
                half2 impact:TEXCOORD1; float2 depthHeight:TEXCOORD2;
            };
            Varyings Vert(Attributes v) {
                Varyings o;
                float3 p=TransformObjectToWorld(v.position);
                o.clip=TransformWorldToHClip(p);
                o.color=half4(RainDisplay(RainRadiance(p)*lerp(.87,1.18,_RainRipple)),v.color.a);
                o.uv=2*v.uv-1;
                o.impact=v.color.rg;
                o.depthHeight=float2(-TransformWorldToView(p).z,p.y-_RainRoadHeight);
                return o;
            }
            half4 Frag(Varyings i):SV_Target {
                float r=length(i.uv);
                float alpha;
                if (_RainRipple>.5) {
                    float2 axis; sincos(i.impact.y*6.283185,axis.y,axis.x);
                    float ring=1-smoothstep(.055,.23,abs(r-.70));
                    float crescent=.07+.93*saturate(dot(i.uv,axis)*1.6+.35);
                    float crown=1-smoothstep(.045,.37,r);
                    crown+=.48*(1-smoothstep(.025,.16,length(i.uv-axis*.45)));
                    alpha=lerp(crown,ring*crescent+.35*crown,i.impact.x);
                } else {
                    float seed=i.impact.y*13.7;
                    float fringe=.11*sin(10*i.uv.x+3*i.uv.y+seed)*sin(8*i.uv.y-2*i.uv.x-seed);
                    float mist=pow(saturate(1-r+fringe),1.45);
                    float2 bead=(i.uv-float2(.3,-.2))*float2(2.2,1.3);
                    float spatter=1-smoothstep(.04,.36,r);
                    spatter+=.65*(1-smoothstep(.05,.48,length(bead)));
                    alpha=lerp(spatter,mist,i.impact.x)*smoothstep(.005,.22,i.depthHeight.y);
                    if(_RainSoftDepth>.5){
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

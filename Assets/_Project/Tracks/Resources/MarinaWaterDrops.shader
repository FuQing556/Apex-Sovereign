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
            // 0 = airborne mist, 1 = pavement ripple, 2 = connected tyre water sheet.
            float _WaterShape, _RainSoftDepth, _RainRoadHeight;
            struct Attributes {float3 position:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0;};
            struct Varyings {
                float4 clip:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0;
                half2 impact:TEXCOORD1; float2 depthHeight:TEXCOORD2; half2 axis:TEXCOORD3; float2 mistUV:TEXCOORD4;
            };
            Varyings Vert(Attributes v) {
                Varyings o;
                float3 p=TransformObjectToWorld(v.position);
                o.clip=TransformWorldToHClip(p);
                float3 light=RainRadiance(p);
                float ripple=1-saturate(abs(_WaterShape-1));
                o.color=half4(RainDisplay(light*lerp(float3(.85,.99,1.12),float3(1.18,1.18,1.18),ripple)),v.color.a);
                o.uv=2*v.uv-1;
                o.impact=v.color.rg;
                sincos(v.color.g*6.283185,o.axis.y,o.axis.x);
                o.depthHeight=float2(-TransformWorldToView(p).z,p.y-_RainRoadHeight);
                o.mistUV=float2(dot(p.xz,float2(.53,.28)),dot(p.xz,float2(-.39,.75)))+_Time.y*float2(-.36,.22)+p.y*float2(.51,-.37);
                return o;
            }
            half4 Frag(Varyings i):SV_Target {
                float alpha;
                half glint=0;
                if (_WaterShape>.5 && _WaterShape<1.5) {
                    float r=length(i.uv);
                    float ring=1-smoothstep(.055,.23,abs(r-.70));
                    float crescent=.07+.93*saturate(dot(i.uv,i.axis)*1.6+.35);
                    float crown=1-smoothstep(.045,.37,r);
                    crown+=.48*(1-smoothstep(.025,.16,length(i.uv-i.axis*.45)));
                    alpha=lerp(crown,ring*crescent+.35*crown,i.impact.x);
                } else {
                    float n=MarinaNoise(i.mistUV);
                    if (_WaterShape>1.5) {
                        float u=i.uv.x*.5+.5;
                        float age=i.uv.y*.5+.5;
                        // The noise and lighting vary along the entire wake, independent
                        // of how many geometry rows were sampled between physics steps.
                        float flow=MarinaNoise(i.mistUV*3.7+i.axis*5+float2(u*2,n));
                        float droplets=MarinaNoise(i.mistUV*12+i.axis*17+float2(flow*2,u));
                        float lace=smoothstep(.32,.72,droplets+.26*(flow-.5));
                        float lip=.44+.39*(n-.5)+.24*(flow-.5);
                        float feather=smoothstep(0,.20,u)*(1-smoothstep(.54+.18*n,.97,u));
                        float film=(.065+.18*flow)*(.48+.52*droplets);
                        // Only broken patches of the lip catch a lamp. A connected
                        // highlight along both axles looks like two white headlights.
                        glint=(1-smoothstep(.018,.17+fwidth(u),abs(u-lip)))
                            *smoothstep(.44,.74,flow)*lace*.47*(1-age);
                        alpha=feather*(film+glint)*lerp(1,lace,smoothstep(.025,.45,age)*.86);
                    } else {
                        // Airborne droplets merge into a soft volume. The envelope is
                        // circular and reaches zero before every billboard edge.
                        float r2=dot(i.uv,i.uv);
                        float grain=MarinaNoise(i.uv*2.3+i.axis*11+n);
                        float radius=.66+.24*grain;
                        alpha=(1-smoothstep(.02,radius*radius,r2))*(.12+.25*grain);
                        glint=.13*smoothstep(.56,.80,grain);
                    }
                    if(_RainSoftDepth>.5){
                        clip(alpha*i.color.a-.002);
                        float depth=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.clip));
                        float room=LinearEyeDepth(depth,_ZBufferParams)-i.depthHeight.x;
                        alpha*=smoothstep(0,.22,room);
                    }
                }
                return half4(i.color.rgb*(1+.62*glint),i.color.a*alpha);
            }
            ENDHLSL
        }
    }
}

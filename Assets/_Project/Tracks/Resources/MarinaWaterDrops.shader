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
                float3 light=RainRadiance(p);
                o.color=half4(RainDisplay(light*lerp(float3(.80,.98,1.20),float3(1.18,1.18,1.18),_RainRipple)),v.color.a);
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
                if (_RainRipple>.5) {
                    float r=length(i.uv);
                    float ring=1-smoothstep(.055,.23,abs(r-.70));
                    float crescent=.07+.93*saturate(dot(i.uv,i.axis)*1.6+.35);
                    float crown=1-smoothstep(.045,.37,r);
                    crown+=.48*(1-smoothstep(.025,.16,length(i.uv-i.axis*.45)));
                    alpha=lerp(crown,ring*crescent+.35*crown,i.impact.x);
                } else {
                    // Use uneven cells along the ejected sheet. Their edges
                    // catch light only in spots: continuous periodic stripes
                    // look like wheel tracks from the chase camera.
                    float n=MarinaNoise(i.mistUV);
                    float trail=.5-.5*i.uv.y;
                    float bend=(.17*i.axis.x+.47*(n-.5))*trail;
                    float x=i.uv.x+bend;
                    float edge=1-smoothstep(.43,.98,abs(x));
                    float lengthFade=smoothstep(0,.12,trail)*(1-smoothstep(.51,1,trail));
                    float2 uv=float2(x*6,trail*5)+i.axis*23.7;
                    float flow=MarinaNoise(uv+float2(n*1.8,x*.87));
                    float drops=MarinaNoise(uv*2.9+float2(flow*2.6,5.9));
                    float clearWater=smoothstep(.25,.71,flow)*(.15+.12*(1-trail));
                    float tornLip=1-smoothstep(.018,.09+min(.13,fwidth(flow)),abs(flow-.54));
                    float beads=smoothstep(.60,.83,drops);
                    glint=tornLip*smoothstep(.42,.74,drops)+beads*.57;
                    alpha=edge*lengthFade*(clearWater+glint*(.73+.21*i.impact.x));
                    // The torn end of the lifted sheet atomizes. Fade this diffuse
                    // part to zero at every mesh edge so a passing puddle never
                    // leaves a rectangular veil behind the car.
                    float tail=smoothstep(.28,.60,trail)*(1-smoothstep(.67,1,trail));
                    float cloud=tail*saturate(1-x*x)*smoothstep(.15,.78,n*.65+flow*.35);
                    alpha+=(1-alpha)*cloud*lerp(.12,.29,i.impact.x);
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

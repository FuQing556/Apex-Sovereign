Shader "Apex/Mountain Cascade" {
    Properties { _CrestGlint("Highlights on broken water", Range(0,2))=1 }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-80" "RenderType"="Transparent"}
        Pass {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Ridge skyline.hlsl"
            struct Vertex { float3 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float2 horizon:TEXCOORD1; };
            CBUFFER_START(UnityPerMaterial)
                float _CrestGlint;
            CBUFFER_END
            struct Varyings { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half fog:TEXCOORD1; half vertical:TEXCOORD2; float2 horizon:TEXCOORD3;float3 world:TEXCOORD4;half3 normal:TEXCOORD5;};
            Varyings Vert(Vertex v){
                Varyings o;
                o.world=TransformObjectToWorld(v.positionOS);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.vertical=saturate(1-abs(o.normal.y));
                o.uv=v.uv;
                o.horizon=v.horizon;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            float Hash(float2 p){
                float3 q=frac(p.xyx*float3(.1031,.11369,.13787));
                q+=dot(q,q.yzx+19.19);
                return frac((q.x+q.y)*q.z);
            }
            float WaterNoise(float2 p){
                float2 cell=floor(p),u=frac(p);u=u*u*(3-2*u);
                return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),u.x),
                            lerp(Hash(cell+float2(0,1)),Hash(cell+1),u.x),u.y);
            }
            half4 Frag(Varyings i):SV_Target{
                float3 V=GetWorldSpaceNormalizeViewDir(i.world);
                half3 N=normalize(i.normal);
                if(dot(N,V)<0)N=-N;
                half2 sky=RidgeSkyVisibility(i.horizon);
                Light key=GetMainLight();
                float morning=_ApexRidgeDawn.z;
                float direct=_ApexRidgeDawn.w*sky.y;
                half3 ambient=SampleSH(half3(0,1,0))*(.69+.31*sky.x);
                if(i.uv.x>1.5){
                    float2 p=i.world.xz;
                    float wind=WaterNoise(p*.16+float2(.08,-.03)*_Time.y);
                    float2 phase=float2(dot(p,float2(3.8,5.2)),dot(p,float2(-7.2,3.1)))+
                        wind*2.5-_Time.y*float2(2.1,2.7);
                    float2 wave=cos(phase)/(1+fwidth(phase)*fwidth(phase));
                    float3 waterNormal=normalize(N+float3(.034*wave.x+.018*wave.y,0,.040*wave.x-.023*wave.y));
                    float fresnel=.035+.67*pow(1-saturate(dot(waterNormal,V)),3);
                    float sheen=pow(saturate(dot(waterNormal,normalize(V+key.direction))),150)*direct;
                    float shallows=smoothstep(.69,.99,i.uv.y+.018*(wind-.5));
                    half3 bottom=lerp(half3(.038,.108,.11),half3(.15,.174,.109),shallows);
                    half3 skyTint=lerp(half3(.095,.17,.24),half3(.30,.31,.30),morning);
                    half3 lake=bottom*ambient+skyTint*ambient*fresnel+key.color*sheen*.30;
                    return half4(MixFog(lake,i.fog),lerp(.96,.48,shallows));
                }
                float u=i.uv.x/1.08;
                float t=i.uv.y-_Time.y*.76;
                float large=WaterNoise(float2(4.5*u+.19*sin(i.uv.y*2),t*.95));
                float plumes=WaterNoise(float2(u*13+.60*large,t*1.8));
                float smoothWater=WaterNoise(float2(u*2.2,i.uv.y*.42));
                float veins=WaterNoise(float2(u*29+.89*large,t*1.15));
                float foam=smoothstep(.35,.84,.28*large+.21*plumes+.32*i.vertical+.12*smoothWater+.17*veins);
                float ragged=.045+.030*plumes+.019*sin(13*t+u*4);
                float edge=smoothstep(ragged-.045,ragged,min(u,1-u));
                float sheets=smoothstep(.14,.55,plumes+.22*large);
                half3 light=ambient+key.color*(.11+.45*sky.y);
                half3 water=lerp(half3(.038,.135,.17),half3(.83,.88,.87),foam)*light;

                // The bright streaks travel with the current in metre-scaled UVs.
                // Keep subpixel highlights soft at the distance of the far ridge.
                float2 facetUV=float2(u*24+.65*large,t*2.1);
                float spark=WaterNoise(facetUV);
                float aa=clamp(fwidth(spark),.025,.18);
                float glints=smoothstep(.80-aa,.89+aa,spark)*foam;
                float3 H=normalize(V+key.direction);
                float facing=abs(dot(N,H));
                float reflection=.25+1.25*pow(facing,5);
                float skyFlash=.23*morning*sky.x;
                water+=_CrestGlint*glints*(half3(.75,.84,.91)*skyFlash+
                    key.color*(1.7*direct*reflection));
                return half4(MixFog(water,i.fog),edge*lerp(.55,.96,foam)*lerp(.52,1,sheets));
            }
            ENDHLSL
        }
    }
}

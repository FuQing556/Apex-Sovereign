Shader "Apex/Cascade Spindrift" {
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-77" "RenderType"="Transparent"}
        Pass {
            Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Ridge skyline.hlsl"
            struct Vertex {float3 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;float2 horizon:TEXCOORD1;};
            struct Varyings {float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;float2 uv:TEXCOORD2;half fog:TEXCOORD3;half2 horizon:TEXCOORD4;};
            Varyings Vert(Vertex v){
                Varyings o;
                o.world=TransformObjectToWorld(v.positionOS);
                float flutter=sin(v.uv.y+_Time.y*.77+o.world.x*.17)*v.uv.x;
                o.world+=float3(.38*flutter,.43*flutter,.20*flutter);
                o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.clip=TransformWorldToHClip(o.world);o.uv=v.uv;o.horizon=v.horizon;
                o.fog=ComputeFogFactor(o.clip.z);return o;
            }
            float MistHash(float2 p){return frac(sin(dot(p,float2(34.13,57.71)))*37391.41);}
            float MistNoise(float2 p){
                float2 f=frac(p),i=floor(p);f=f*f*(3-2*f);
                return lerp(lerp(MistHash(i),MistHash(i+float2(1,0)),f.x),
                            lerp(MistHash(i+float2(0,1)),MistHash(i+1),f.x),f.y);
            }
            half4 Frag(Varyings i):SV_Target{
                float2 q=float2(i.world.x*.16+i.world.z*.11,i.world.y*.22-i.world.z*.10)+i.uv.y;
                float moving=_Time.y*.28;
                half pockets=MistNoise(q+float2(-moving*.4,-moving));
                pockets=.65*pockets+.35*MistNoise(2.3*q+float2(moving*.35,-moving*.80));
                half facing=saturate(dot(normalize(i.normal),GetWorldSpaceNormalizeViewDir(i.world)));
                // Several drifts overlap at a ledge. Keep the individual shells
                // thin so that a rock or the falling sheet remains visible through them.
                half alpha=facing*facing*smoothstep(.24,.79,pockets)*.24h;
                half2 sky=RidgeSkyVisibility(i.horizon);
                Light sun=GetMainLight();
                half3 V=GetWorldSpaceNormalizeViewDir(i.world);
                half silver=pow(saturate(dot(-V,sun.direction)*.5+.5),3);
                half3 light=SampleSH(half3(0,1,0))*(.76+.24*sky.x)+sun.color*(.14+.25*sky.y);
                light+=sun.color*sky.y*_ApexRidgeDawn.w*(.17+.83*silver)*smoothstep(.28,.75,pockets);
                return half4(MixFog(half3(.70,.82,.83)*light,i.fog),alpha);
            }
            ENDHLSL
        }
    }
}

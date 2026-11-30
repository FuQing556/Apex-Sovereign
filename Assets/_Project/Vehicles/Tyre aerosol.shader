Shader "Apex/Tyre Aerosol" {
    Properties {
        [NoScaleOffset] _BaseMap("Evolving density / internal shading", 2D)="white"{}
        [HideInInspector] _SoftIntersection("Depth feather", Float)=0
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../Tracks/MarinaLighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _SoftIntersection;
            CBUFFER_END
            struct Input {float4 position:POSITION;half4 color:COLOR;float4 uv:TEXCOORD0;};
            struct Vary {float4 clip:SV_POSITION;half4 color:COLOR;float4 uv:TEXCOORD0;float eyeDepth:TEXCOORD1;float height:TEXCOORD2;};
            Vary Vert(Input v){
                Vary o;
                float3 world=TransformObjectToWorld(v.position.xyz);
                o.clip=TransformWorldToHClip(world);o.eyeDepth=-TransformWorldToView(world).z;
                o.uv=v.uv;o.height=v.uv.y;
                float sn,cs;sincos(v.uv.w*6.2831853,sn,cs);
                o.uv.xy=mul(float2x2(cs,-sn,sn,cs),v.uv.xy-.5)+.5;
                float3 illumination;
                if(_MarinaLampCount>.5){
                    float2 uv=saturate((world.xz-_MarinaFieldUV.xy)*_MarinaFieldUV.zw);
                    float3 spill=SAMPLE_TEXTURE2D_LOD(_MarinaIrradiance,sampler_MarinaIrradiance,uv,0).rgb;
                    illumination=float3(.18,.21,.28)+min(float3(1.15,1.15,1.15),1.25*spill);
                    illumination+=.26*ApexHeadlight(world,GetWorldSpaceNormalizeViewDir(world));
                }else{
                    Light sun=GetMainLight();
                    illumination=clamp(.18+SampleSH(float3(0,1,0))+.42*sun.color,.28,1.6);
                }
                o.color=half4(v.color.rgb*illumination,v.color.a);return o;
            }
            half4 Frag(Vary i):SV_Target{
                float age=saturate(i.uv.z)*7;
                float2 local=clamp(i.uv.xy,.014,.986);
                float2 cell=float2(floor(age),min(3.0,floor(saturate(i.uv.w)*4)));
                float2 tile=float2(.125,.25);
                float2 uv=(local+cell)*tile;
                half2 a=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rg;
                half2 b=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv+float2(step(cell.x,6)*tile.x,0)).rg;
                half2 volume=lerp(a,b,frac(age));
                // The near-contact layer has very little thickness at the road. Fade its
                // lower profile even on cameras that omit the opaque depth texture.
                half alpha=i.color.a*volume.r*smoothstep(.16,.57,i.height+.08*saturate(i.uv.z));
                if(_SoftIntersection>.5){
                    float raw=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.clip));
                    float distanceToSurface=LinearEyeDepth(raw,_ZBufferParams)-i.eyeDepth;
                    alpha*=smoothstep(0,1.35,distanceToSurface);
                }
                return half4(i.color.rgb*(.78+.42*volume.g),alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

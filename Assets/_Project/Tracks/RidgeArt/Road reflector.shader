Shader "Apex/Ridge Road Reflector" {
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Race/RaceHeadlight.hlsl"
            struct In{float3 pos:POSITION;float3 normal:NORMAL;};
            struct Out{float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;half fog:TEXCOORD2;};
            Out Vert(In v){
                Out o;o.world=TransformObjectToWorld(v.pos);o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);o.fog=ComputeFogFactor(o.clip.z);return o;
            }
            half4 Frag(Out i):SV_Target{
                half3 normal=normalize(i.normal);
                Light sun=GetMainLight();
                half3 base=half3(.68,.26,.036)*(max(.035,SampleSH(normal))+.55*sun.color*saturate(dot(normal,sun.direction)));
                float3 toLamp=SafeNormalize(_ApexHeadlampPosition.xyz-i.world);
                float3 toEye=GetWorldSpaceNormalizeViewDir(i.world);
                half alignment=smoothstep(.94,.997,dot(toLamp,toEye));
                // A delineator returns incident headlight towards the car and stays dim
                // when viewed from above. Its signal dies as the car passes the panel.
                half3 returnLight=ApexHeadlight(i.world,normal)*half3(2.65,1.21,.22)*alignment;
                return half4(MixFog(base+returnLight,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}

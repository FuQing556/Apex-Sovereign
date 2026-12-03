Shader "Apex/Ridge Track Verge" {
    Properties {
        [NoScaleOffset] _Turf ("Cut mountain grass",2D)="gray"{}
        [NoScaleOffset] _Aggregate ("Weathered aggregate",2D)="gray"{}
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Ridge road lighting.hlsl"
            TEXTURE2D(_Turf); SAMPLER(sampler_Turf);
            TEXTURE2D(_Aggregate); SAMPLER(sampler_Aggregate);
            struct In{float3 pos:POSITION;float3 normal:NORMAL;float2 metric:TEXCOORD0;float2 horizon:TEXCOORD1;float2 surface:TEXCOORD2;};
            struct Out{float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;float2 metric:TEXCOORD2;float2 horizon:TEXCOORD3;float2 surface:TEXCOORD4;half fog:TEXCOORD5;};
            Out Vert(In v){
                Out o;o.world=TransformObjectToWorld(v.pos);o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);o.metric=v.metric;o.horizon=v.horizon;
                o.surface=v.surface;o.fog=ComputeFogFactor(o.clip.z);return o;
            }
            half4 Frag(Out i):SV_Target{
                float2 ground=i.world.xz;
                half3 turf=SAMPLE_TEXTURE2D(_Turf,sampler_Turf,ground*.74).rgb;
                half stone=SAMPLE_TEXTURE2D(_Aggregate,sampler_Aggregate,ground*1.12).g;
                float patch=RidgeRoadNoise(ground*.48);
                half3 colour;
                if(i.surface.y<.5){
                    // Narrow gravel drainage at the kerb lip, then cut turf to the rail.
                    half grit=1-smoothstep(.055,.15,i.surface.x+.067*(patch-.5));
                    half3 grass=turf*lerp(half3(.60,.69,.49),half3(.92,.97,.71),patch);
                    half3 gravel=half3(.105,.092,.069)+stone*.72;
                    colour=lerp(grass,gravel,grit);
                }else{
                    // Precast edge: fine, worn paint on aggregate with a joint between units.
                    half green=step(1.5,i.surface.y);
                    half3 paint=lerp(half3(.50,.52,.47),half3(.075,.26,.19),green);
                    float lip=abs(i.surface.x-.87);
                    half chips=smoothstep(.68,.90,patch+.17*RidgeRoadNoise(ground*7.0)-.75*lip);
                    float endDist=min(i.metric.x,i.metric.y);
                    float footprint=max(.003,fwidth(endDist));
                    half joint=(1-smoothstep(.002,.013+footprint,endDist))*saturate(.022/footprint);
                    colour=lerp(paint*(.66+.48*patch+stone*.50),half3(.20,.195,.17),chips)*(1-.52*joint);
                }
                half3 normal=normalize(i.normal);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world),i.world,half4(1,1,1,1));
                half3 lit=colour*RidgeRoadLight(i.world,normal,i.clip,i.horizon,sun);
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

Shader "Apex/Saddle Close Scenery"
{
    Properties
    {
        [MainColor] _BaseColor("Surface colour", Color)=(.5,.5,.5,1)
        [NoScaleOffset] _Detail("Fractured surface",2D)="gray"{}
        _GrainScale("Detail repeats per metre",Float)=.4
        [HideInInspector] _Cull("Culling",Float)=2
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
        Pass
        {
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _SADDLE_MINERAL
            #pragma shader_feature_local_fragment _SADDLE_MASONRY
            #pragma shader_feature_local_fragment _SADDLE_FOLIAGE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Ridge road lighting.hlsl"
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _GrainScale;
            CBUFFER_END
            struct Vertex {float3 pos:POSITION;float3 normal:NORMAL;float2 horizon:TEXCOORD1;float2 recess:TEXCOORD2;half4 colour:COLOR;};
            struct Pixel {float4 clip:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;half2 horizon:TEXCOORD2;half fog:TEXCOORD3;half2 recess:TEXCOORD4;half4 colour:COLOR;};
            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.world=TransformObjectToWorld(v.pos);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.horizon=v.horizon;
                o.recess=v.recess;
                o.colour=v.colour;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Pixel i, FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target
            {
                float3 p=i.world;
                half3 n=normalize(i.normal);
                n*=IS_FRONT_VFACE(front,1.0h,-1.0h);
                half3 surface=_BaseColor.rgb;
                #if defined(_SADDLE_MINERAL)
                    float3 w=pow(abs(n),4); w/=max(.001,dot(w,float3(1,1,1)));
                    float3 tex=p*_GrainScale;
                    half3 detail=w.x*SAMPLE_TEXTURE2D(_Detail,sampler_Detail,tex.zy).rgb
                            +w.y*SAMPLE_TEXTURE2D(_Detail,sampler_Detail,tex.xz).rgb
                            +w.z*SAMPLE_TEXTURE2D(_Detail,sampler_Detail,tex.xy).rgb;
                    #if defined(_SADDLE_MASONRY)
                        half toolMarks=dot(detail,half3(.21,.72,.07));
                        half weather=RidgeRoadNoise(p.xz*.36+p.y*.19);
                        surface*=lerp(half3(.79,.83,.76),half3(1.08,1.05,.99),weather)*(.83h+.75h*toolMarks);
                    #else
                        surface*=.18+2.1*detail;
                    #endif
                #endif
                Light sun=GetMainLight(TransformWorldToShadowCoord(p),p,half4(1,1,1,1));
                #if defined(_SADDLE_MINERAL)
                    // The eastern lip clips shafts above its apparent ceiling.
                    // Only the cave carries this survey in UV2. Local lamps
                    // and headlights can illuminate the covered floor.
                    half ceiling=1-i.recess.y;
                    sun.color*=1-smoothstep(ceiling-.012h,ceiling+.012h,sun.direction.y)*saturate(i.recess.y*30);
                #endif
                half3 light=RidgeRoadLight(p,n,i.clip,i.horizon,sun);
                #if defined(_SADDLE_MASONRY)
                    // These freestanding faces receive diffuse light from the
                    // open valley. Respect the map's animated trilight even
                    // while Unity is updating the ambient probe at dawn.
                    half3 openSky=max(SampleSH(half3(0,1,0)),unity_AmbientSky.rgb)*RidgeSkyVisibility(i.horizon).x;
                    half skyFraction=.39h+.34h*(n.y*.5h+.5h);
                    light=max(light,openSky*skyFraction+unity_AmbientEquator.rgb*.17h);
                #endif
                #if defined(_SADDLE_MINERAL)
                    light=max(0,light-max(0,SampleSH(n))*RidgeSkyVisibility(i.horizon).x*saturate(i.recess.x));
                #endif
                #if defined(_SADDLE_FOLIAGE)
                    surface*=i.colour.rgb;
                    half patch=RidgeRoadNoise(p.xz*.79+p.y*.15);
                    half tip=RidgeRoadNoise(float2(p.x+p.y,p.z-p.y)*5.3);
                    surface*=lerp(half3(.76,.83,.78),half3(1.11,1.06,1.08),.72*patch+.28*tip);
                    // Light passes through the thin leaves and corollas.
                    // Preserve their colour in the blue-hour shade below the pass.
                    half sky=RidgeSkyVisibility(i.horizon).x;
                    light=max(light,SampleSH(half3(0,1,0))*(.92*sky*i.colour.a));
                    light+=sun.color*(.17*i.colour.a*(1-abs(dot(n,sun.direction)))*sun.shadowAttenuation)*RidgeSkyVisibility(i.horizon).y;
                #endif
                half3 lit=MixFog(surface*light,i.fog);
                #if defined(_SADDLE_MASONRY)
                    lit=RidgeMountainAir(lit,p,n,i.horizon);
                #endif
                return half4(lit,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

Shader "Apex/Racing Lacquer" {
    Properties {
        [MainColor] _BaseColor("Pigment", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Base map", 2D) = "white" {}
        _Metallic("Metallic", Range(0,1))=.2
        _Smoothness("Base smoothness", Range(0,1))=.75
        [HideInInspector] _ClearCoat("Clear coat", Float)=1
        _ClearCoatMask("Clear coat coverage", Range(0,1))=.8
        _ClearCoatSmoothness("Clear coat smoothness", Range(0,1))=.91
        [HideInInspector] _Cutoff("Cutoff", Float)=.5
        [HideInInspector] _Surface("Surface", Float)=0
        [HideInInspector] _SrcBlend("Source blend", Float)=1
        [HideInInspector] _DstBlend("Destination blend", Float)=0
        [HideInInspector] _SrcBlendAlpha("Source alpha", Float)=1
        [HideInInspector] _DstBlendAlpha("Destination alpha", Float)=0
        [HideInInspector] _ZWrite("ZWrite", Float)=1
        [HideInInspector] _Cull("Cull", Float)=0
        [HideInInspector] _XRMotionVectorsPass("XR motion vectors", Float)=0
    }
    SubShader {
        Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="ComplexLit"}
        Pass {
            Name "ForwardLit"
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LacquerFragment
            #pragma shader_feature_local_fragment _CLEARCOAT
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHAPREMULTIPLY_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "../Tracks/MarinaLighting.hlsl"
            #include "../Tracks/MarinaMediaReflection.hlsl"
            #include "Car rain film.hlsl"
            float4 _MarinaLacquerGrid;
            TEXTURE2D(_MarinaLacquerPanels);
            TEXTURE2D(_MarinaLacquerArtwork);SAMPLER(sampler_MarinaLacquerArtwork);

            float3 StripReflection(float4 lamp,float3 p,float3 ray,float3 n) {
                if(lamp.w<2.5)return 0;
                float3 toLamp=lamp.xyz-p;
                float distanceSq=max(.01,dot(toLamp,toLamp));
                float distanceM=sqrt(distanceSq);
                if(distanceM>58)return 0;
                // Closest point on the vertical luminous face to the reflection ray.
                // Small bridge uplighters and taller shop/mast lights have different footprints.
                float halfHeight=lamp.w>10.5?.4:1.5;
                float along=(dot(toLamp,ray)*ray.y-toLamp.y)/max(.001,1-ray.y*ray.y);
                toLamp.y+=clamp(along,-halfHeight,halfHeight);
                float3 direction=normalize(toLamp);
                float facing=dot(direction,ray);
                if(facing<=0)return 0;
                float angleSq=dot(direction-ray,direction-ray);
                float width=.060+.8/distanceM;
                float core=exp2(-angleSq/(width*width));
                float base=exp2(-angleSq/.065);
                float visibility=saturate(dot(n,direction)*5)*(1-smoothstep(27,58,distanceM));
                return MarinaLampColour(lamp.w)*visibility*(6.8*core+.82*base);
            }
            float3 FixturePair(int station,float3 p,float3 ray,float3 n) {
                return StripReflection(MarinaEmitter(station,1),p,ray,n)
                    +StripReflection(MarinaEmitter(station,2),p,ray,n);
            }
            float3 TrackReflection(float3 p,float3 n,float3 eye,float coverage) {
                if(_MarinaLacquerGrid.z<=0)return 0;
                float2 uv=(p.xz-_MarinaFieldUV.xy)*_MarinaFieldUV.zw;
                if(any(uv<0)||any(uv>=1))return 0;
                float index=LOAD_TEXTURE2D(_MarinaIrradiance,int2(uv*_MarinaLacquerGrid.xy)).a-1;
                if(index<0)return 0;
                float route=index*_MarinaLacquerGrid.z;
                float3 ray=reflect(-eye,n);
                float station=route*_MarinaLampCount;
                int base=(int)floor(station);
                float3 sources=lerp(FixturePair(base,p,ray,n),FixturePair(base+1,p,ray,n),smoothstep(0,1,frac(station)));
                int cell=(int)floor(route*_MarinaLacquerGrid.w);
                float mip=lerp(5,2,_ClearCoatSmoothness);
                float3 panels=MarinaReflectedMedia(_MarinaLacquerPanels,TEXTURE2D_ARGS(_MarinaLacquerArtwork,sampler_MarinaLacquerArtwork),cell,0,p,ray,mip)
                    +MarinaReflectedMedia(_MarinaLacquerPanels,TEXTURE2D_ARGS(_MarinaLacquerArtwork,sampler_MarinaLacquerArtwork),cell,3,p,ray,mip);
                float fresnel=.045+.955*pow(1-saturate(dot(n,eye)),5);
                return (sources+3.2*panels)*fresnel*coverage;
            }
            void LacquerFragment(Varyings input,out half4 outColor:SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                ,out uint layers:SV_Target1
                #endif
            ){
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n=NormalizeNormalPerPixel(input.normalWS);
                float3 eye=GetWorldSpaceNormalizeViewDir(input.positionWS);
                float rim,film;
                input.normalWS=CarWaterNormal(input.positionWS,n,rim,film);
                LitPassFragment(input,outColor
                    #ifdef _WRITE_RENDERING_LAYERS
                    ,layers
                    #endif
                );
                if(rim>0){
                    // The bead's second interface catches sky/probe light. The glass
                    // stays transmissive and the pigment under the bead stays visible.
                    float3 sky=max(0,SampleSH(input.normalWS));
                    outColor.rgb+=rim*(.058+.40*sky)*(0.45+.55*(1-saturate(dot(eye,input.normalWS))));
                }
                #if defined(_CLEARCOAT)
                    outColor.rgb+=TrackReflection(input.positionWS,input.normalWS,eye,_ClearCoatMask);
                #elif defined(_SURFACE_TYPE_TRANSPARENT)
                    if(film>0 && _MarinaEconomyRain<.5)
                        outColor.rgb+=TrackReflection(input.positionWS,input.normalWS,eye,film*.20+rim*.60);
                #endif
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Complex Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Complex Lit/GBuffer"
        UsePass "Universal Render Pipeline/Complex Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Complex Lit/DepthNormalsOnly"
        UsePass "Universal Render Pipeline/Complex Lit/Meta"
        UsePass "Universal Render Pipeline/Complex Lit/MotionVectors"
        UsePass "Universal Render Pipeline/Complex Lit/XRMotionVectors"
    }
    FallBack "Universal Render Pipeline/Complex Lit"
}

Shader "Apex/Mountain Foliage" {
    Properties {
        [MainTexture] _BaseMap("Needles and branches",2D)="white"{}
        [MainColor] _BaseColor("Leaf tint",Color)=(1,1,1,1)
        _Cutoff("Cutout",Range(0,1))=.34
        _PetalLight("Light transmitted through petals",Range(0,1))=0
        [HideInInspector] _AlphaClip("Alpha clip",Float)=1
        [HideInInspector] _Cull("Cull",Float)=0
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Ridge skyline.hlsl"
            #include "../../Race/RaceHeadlight.hlsl"
            half _PetalLight;

            struct Vertex { float3 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float2 horizon:TEXCOORD1; };
            struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; half3 normal:TEXCOORD2; half fog:TEXCOORD3; half2 horizon:TEXCOORD4; };
            Varyings Vert(Vertex v) {
                Varyings o;
                o.world=TransformObjectToWorld(v.pos);
                o.clip=TransformWorldToHClip(o.world);
                o.uv=v.uv;o.horizon=v.horizon;
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i):SV_Target {
                half4 leaf=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;
                clip(leaf.a-_Cutoff);
                half2 visibility=RidgeSkyVisibility(i.horizon);
                Light key=GetMainLight(TransformWorldToShadowCoord(i.world),i.world,half4(1,1,1,1));
                // Two-sided boughs share a rounded crown. Flat crossed sheets must
                // not alternate between pure gold and black on the same tree.
                half tip=smoothstep(.08,.98,i.uv.y);
                half facing=abs(dot(normalize(i.normal),key.direction));
                half diffuse=(.22+.30*facing+.29*tip)*visibility.y*key.shadowAttenuation;
                half3 fill=SampleSH(half3(0,1,0))*(.68+.23*tip)*visibility.x;
                half3 lamp=ApexHeadlight(i.world,GetWorldSpaceNormalizeViewDir(i.world));
                half thin=saturate((leaf.r-leaf.g)*3+.3)*_PetalLight;
                half3 light=fill*(1+thin*.58)+key.color*diffuse+lamp*.40;
                light+=key.color*thin*(.015+.16*visibility.y)*i.horizon.y;
                half3 lit=leaf.rgb*lerp(half3(.83,1.03,.95),half3(1.11,.98,1.05),thin)*light;
                // Distant crowns share the same column of sunlit air as their hillside.
                return half4(RidgeMountainAir(MixFog(lit,i.fog),i.world,half3(0,1,0),i.horizon),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

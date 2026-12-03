Shader "Apex/Ridge Circuit Asphalt" {
    Properties {
        _BaseMap ("Exposed chips (RGB) and roughness (A)", 2D) = "gray" {}
        _WeatherMap ("Oxidised binder, sealed cracks and sediment", 2D) = "gray" {}
        [Normal] _BumpMap ("Exposed chip relief", 2D) = "bump" {}
        _SurfaceWear ("Surface wear", Range(0,1.8)) = 1
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass {
            Tags {"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Ridge road lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_WeatherMap); SAMPLER(sampler_WeatherMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float _SurfaceWear;
            CBUFFER_END
            struct Vertex { float3 pos:POSITION; float3 normal:NORMAL; float2 road:TEXCOORD1; float2 repair:TEXCOORD2; float2 horizon:TEXCOORD3; };
            struct Varyings { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 road:TEXCOORD2; half fog:TEXCOORD3; float2 repair:TEXCOORD4; float2 horizon:TEXCOORD5; };
            Varyings Vert(Vertex v){
                Varyings o; VertexPositionInputs p=GetVertexPositionInputs(v.pos);
                o.clip=p.positionCS;o.world=p.positionWS;o.normal=TransformObjectToWorldNormal(v.normal);
                o.road=v.road;o.repair=v.repair;o.horizon=v.horizon;o.fog=ComputeFogFactor(o.clip.z);return o;
            }
            // A handful of narrow bitumen-sealed fractures on the older
            // surface. Each dies out well before the edge of its 16 m cell.
            float RidgeTarSeal(float2 world, float irregularity, float pixelMetres){
                int2 cell=(int2)floor(world/16);
                float chance=RidgeRoadCorner(cell+int2(34,-7));
                float bearing=RidgeRoadCorner(cell+int2(-19,56));
                float2 axis=float2(cos(6.28*bearing),sin(6.28*bearing));
                float2 local=(frac(world/16)-.5)*16;
                float along=dot(local,axis);
                float across=dot(local,float2(-axis.y,axis.x));
                across+=1.45*(chance-.65)+.16*sin(along*1.3+bearing*8)+.10*irregularity;
                float gap=max(.004,pixelMetres*.55);
                float coverage=(1-smoothstep(.013,.026+gap,abs(across)))*saturate(.052/gap);
                return coverage*(1-smoothstep(1.8+chance,3.8+chance,abs(along)))*smoothstep(.75,.84,chance);
            }
            half4 Frag(Varyings i):SV_Target{
                float2 world=i.world.xz;
                // About 1.15 m per stone plate. Its long wavelengths have
                // already been removed when baking the worn chip albedo.
                float2 grainUV=world*.87;
                half4 chip=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,grainUV);
                float weather=RidgeRoadNoise(world*.064+float2(7,11));
                float runoff=RidgeRoadNoise(world*.13+float2(13,-27));
                // Wear islands are several metres wide. Their two projections
                // turn independently; the thin joint veins do not line up in rows.
                float2 drift=float2(weather-.5,runoff-.5)*.38;
                float2 rotated=float2(-.47*world.x-.883*world.y,.883*world.x-.47*world.y);
                half3 wearA=SAMPLE_TEXTURE2D(_WeatherMap,sampler_WeatherMap,world*.094+drift).rgb;
                half3 wearB=SAMPLE_TEXTURE2D(_WeatherMap,sampler_WeatherMap,rotated*.132+float2(.34,.16)-drift*.6).rgb;
                half3 wear=lerp(wearA,wearB,smoothstep(.32,.64,weather));
                half age=saturate((dot(wear,half3(.2126,.7152,.0722))-.045)*5.1);
                float scour=RidgeRoadNoise(world*.43+drift);
                float fromRacingLine=i.road.x+.24*sin(world.x*.10+world.y*.061);
                half rubber=exp2(-fromRacingLine*fromRacingLine*.13)*lerp(.63,1.0,weather);
                float wheel=abs(fromRacingLine)-.83;
                half polish=exp2(-wheel*wheel*2.9);
                half shoulder=smoothstep(.68,.99,abs(i.road.y)+.12*(scour-.5));
                // The continuous charcoal binder dominates the dry surface.
                // Exposed stone changes the near-field grain; oxidised islands
                // change the base reflectance by at most 0.006 in linear space.
                half3 aggregate=(chip.rgb-.105h)*(.28h+.40h*_SurfaceWear);
                // This smaller projection confines oxidation to palm-sized
                // areas. Limit both extremes even in the most exposed patch.
                half3 mottling=SAMPLE_TEXTURE2D(_WeatherMap,sampler_WeatherMap,rotated*.54+drift*.4).rgb;
                half oxide=clamp((dot(mottling,half3(.2126,.7152,.0722))-.103h)*.29h,-.017h,.028h);
                half3 albedo=half3(.066,.067,.069)+aggregate+
                    _SurfaceWear*(.006h*age-.002h+oxide*(.96h-.26h*rubber));
                albedo=max(albedo,half3(.025,.026,.028));
                albedo*=1-.105*rubber-.035*polish;
                // Thin ribbons of dusty wash stay in pockets beside the kerbs.
                // The path of the tyres wipes the middle clean.
                half wash=shoulder*smoothstep(.27,.76,.46*runoff+.32*scour+.22*age);
                albedo+=half3(.015,.012,.008)*wash;
                // Signed distance to the nearest actual maintenance patch. The joint
                // fades at minification; it should never turn into a long black stripe.
                // A rounded shoulder on the cut and an irregular feathered binder margin.
                float2 border=float2(i.repair.x,(abs(i.repair.y)-1)*2.5);
                float radius=.58;
                float2 corners=border+radius;
                float edge=length(max(corners,0))+min(max(corners.x,corners.y),0)-radius+(scour-.45)*.29;
                float filterWidth=max(.035,fwidth(edge));
                half repair=1-smoothstep(-filterWidth,filterWidth,edge);
                half seam=(1-smoothstep(.025,.095+filterWidth,abs(edge)))*saturate(.10/filterWidth);
                half3 fresh=half3(.050,.052,.055)+aggregate*.65h;
                float pixelMetres=max(length(ddx(world)),length(ddy(world)));
                half seal=RidgeTarSeal(world,scour-.5,pixelMetres)*(1-repair);
                albedo=lerp(albedo,fresh,repair*.91h)*(1-saturate(_SurfaceWear*(.32*seam+.30*seal)));
                half roughness=clamp(chip.a+.06*wash+.035*age-.095*polish-.055*repair,.62h,.97h);
                float2 bump=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,grainUV)).xy;
                half3 n=normalize(i.normal+float3(bump.x,0,bump.y)*(.78+.12*shoulder-.27*polish-.16*repair));
                // A single road triangle can span multiple cascade atlas tiles.
                // Select the tile at its receiver pixel, exactly as URP Lit does.
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world),i.world,half4(1,1,1,1));
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half3 halfway=SafeNormalize(sun.direction+view);
                half glint=pow(saturate(dot(n,halfway)),exp2(2+6*(1-roughness)));
                half3 lit=albedo*RidgeRoadLight(i.world,n,i.clip,i.horizon,sun);
                lit+=sun.color*(1-roughness)*(.029+.012*polish)*glint*sun.shadowAttenuation*RidgeSkyVisibility(i.horizon).y;
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

Shader "Apex/Marina Night" {
    Properties {
        _Surface ("0 architecture, 1 road, 2 bay, 3-4 LED, 5 paving, 6 storefront, 7 sign", Float) = 0
        _Artwork ("Architectural or advertising artwork", 2D) = "gray" {}
        _Aggregate ("Asphalt aggregate", 2D) = "gray" {}
        _WearSurvey ("Rubber, repair patches, moisture and sealed joints", 2D) = "gray" {}
        [Normal] _RoadNormal ("Aggregate normal", 2D) = "bump" {}
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MarinaLighting.hlsl"
            TEXTURE2D(_Artwork); SAMPLER(sampler_Artwork);
            TEXTURE2D(_Aggregate); SAMPLER(sampler_Aggregate);
            TEXTURE2D(_WearSurvey); SAMPLER(sampler_WearSurvey);
            TEXTURE2D(_RoadNormal); SAMPLER(sampler_RoadNormal);
            CBUFFER_START(UnityPerMaterial)
            float _Surface;
            CBUFFER_END
            struct In { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; float2 shelter:TEXCOORD2; };
            struct Out { float4 clip:SV_POSITION; float3 w:TEXCOORD0; half4 ink:COLOR; float2 uv:TEXCOORD1; float3 normal:TEXCOORD2; half2 ambient:TEXCOORD3; };
            Out Vert(In i) {
                Out o;
                o.w=TransformObjectToWorld(i.positionOS.xyz);
                o.clip=TransformWorldToHClip(o.w);
                o.normal=TransformObjectToWorldNormal(i.normalOS);
                o.ink=i.color; o.uv=i.uv; o.ambient=half2(1-.72*saturate(i.shelter.x),i.shelter.y);
                return o;
            }
            half4 Frag(Out i):SV_Target {
                float3 p=i.w,n=normalize(i.normal),eye=GetWorldSpaceNormalizeViewDir(p);
                float3 col=MarinaLinear(i.ink.rgb);
                if (_Surface>5.5 || (_Surface>2.5 && _Surface<4.5)) {
                    float3 image=SAMPLE_TEXTURE2D(_Artwork,sampler_Artwork,i.uv).rgb;
                    #if defined(UNITY_COLORSPACE_GAMMA)
                    image=SRGBToLinear(image);
                    #endif
                    float luma=dot(image,float3(.2126,.7152,.0722));
                    if (_Surface>5.5 && _Surface<6.5) {
                        // Interiors emit light; dark shutter/door frames keep their painted finish.
                        col=image*(.45*i.ambient.x+1.36*smoothstep(.08,.7,luma))+.018*MarinaSpill(p.xz)*i.ambient.x;
                        col+=float3(.012,.044,.061)*pow(1-saturate(abs(dot(n,eye))),3);
                    } else {
                        float scan=i.uv.y*190;
                        float grille=1-.065*(.5+.5*cos(scan*6.283))*saturate(1-fwidth(scan)*2);
                        col=image*grille*(1.05+.66*smoothstep(.25,.82,luma))+.002;
                    }
                } else if (_Surface<1.5 && _Surface>.5) {
                    float2 xy=p.xz;
                    float4 survey=SAMPLE_TEXTURE2D(_WearSurvey,sampler_WearSurvey,float2(i.uv.x,i.uv.y/4450.0));
                    float rubber=survey.r,repair=survey.g,wet=survey.b,tar=survey.a;
                    float2 tex=xy*.80;
                    float3 chippings=SAMPLE_TEXTURE2D(_Aggregate,sampler_Aggregate,tex).rgb;
                    #if defined(UNITY_COLORSPACE_GAMMA)
                    chippings=SRGBToLinear(chippings);
                    #endif
                    float aggregate=dot(chippings,float3(.2126,.7152,.0722));
                    float2 grit=UnpackNormal(SAMPLE_TEXTURE2D(_RoadNormal,sampler_RoadNormal,tex)).xy;
                    float waterFilm=smoothstep(.31,.73,wet);
                    // Polished binder smooths microrelief. The survey puts new aggregate and
                    // bitumen seams in repaired parcels without additional geometry or draw calls.
                    grit*=1-.52*rubber-.24*repair;
                    float3 spill=MarinaSpill(xy);
                    float3 coarse=float3(.027,.033,.040)+chippings*float3(.74,.79,.85);
                    float3 fresh=float3(.015,.020,.027)+chippings*.34;
                    float3 base=lerp(coarse,fresh,repair)*(1-.52*waterFilm)*(1-.31*rubber)*(1-.45*tar);
                    // Shadow map occludes direct light at contact even under the unlit emissive scenery.
                    float sun=GetMainLight(TransformWorldToShadowCoord(p)).shadowAttenuation;
                    col=base*((float3(.37,.43,.58)+spill*(.8+.5*sun))*(.54+.46*sun)+ApexHeadlight(p,n));
                    float3 tangent=normalize(float3(ddy(i.uv.x)*ddx(p.x)-ddx(i.uv.x)*ddy(p.x),0,ddy(i.uv.x)*ddx(p.z)-ddx(i.uv.x)*ddy(p.z))+float3(.000001,0,0));
                    float3 lens=normalize(eye+float3(grit.x,0,grit.y)*lerp(.16,.04,waterFilm));
                    float fres=pow(1-saturate(eye.y),3);
                    float relief=lerp(.14,.035,waterFilm);
                    float3 coatNormal=normalize(float3(grit.x*relief,1,grit.y*relief));
                    float roughness=clamp(.50-.34*waterFilm-.065*repair-.06*tar,.09,.54);
                    float3 skyline=GlossyEnvironmentReflection(reflect(-eye,coatNormal),p,roughness,1,GetNormalizedScreenSpaceUV(i.clip));
                    col+=skyline*(.03+.57*fres)*lerp(.12,1,waterFilm);
                    if(_MarinaLampCount>0) {
                        int id=(int)floor(i.uv.y/32);
                        float3 sheen=0;
                        [unroll] for(int k=-2;k<=2;k++)
                            sheen+=MarinaGlint(MarinaEmitter(id+k,0),p,lens,tangent,waterFilm,aggregate);
                        sheen+=MarinaGlint(MarinaEmitter(id,1),p,lens,tangent,waterFilm,aggregate);
                        sheen+=MarinaGlint(MarinaEmitter(id,2),p,lens,tangent,waterFilm,aggregate);
                        col+=sheen*(.28+.85*fres)*(.45+.55*sun);
                    }
                } else if (_Surface>1.5 && _Surface<2.5) {
                    float2 xy=p.xz;
                    float t=_Time.y*.63;
                    float a=dot(xy,float2(.18,.46))+t,b=dot(xy,float2(.57,-.29))-t*.8;
                    float ripple=sin(a+.7*sin(b*.53))+sin(b)*.55;
                    float3 wn=normalize(float3(.053*cos(a)+.04*cos(b),1,.08*cos(a)-.029*cos(b)));
                    float3 refl=reflect(-eye,wn);
                    float shore=pow(1-saturate(min(i.uv.x,1-i.uv.x)*2),1.7);
                    float2 banks=float2(xy.x+refl.x*46+ripple*1.9,xy.y+refl.z*50);
                    float3 lit=MarinaSpill(banks);
                    float windows=MarinaNoise(float2(banks.x*.18,0));
                    float3 warm=lerp(float3(.02,.30,.49),float3(.78,.21,.09),MarinaNoise(float2(banks.x*.039,5)));
                    col=lerp(float3(.003,.019,.029),float3(.017,.052,.086),pow(1-saturate(dot(wn,eye)),3));
                    float3 shoreReflection=GlossyEnvironmentReflection(refl,p,.21,1,GetNormalizedScreenSpaceUV(i.clip));
                    col+=shoreReflection*(.18+.49*pow(1-saturate(dot(wn,eye)),3));
                    col+=(lit*.48+warm*pow(windows,4)*shore)*(.22+.66*smoothstep(-.6,1.3,ripple));
                    col+=float3(.28,.39,.50)*pow(saturate(dot(refl,normalize(float3(-.50,.32,-.70)))),110);
                } else {
                    float3 spill=MarinaSpill(p.xz)*exp(-max(0,p.y-4)*.045);
                    float orient=.58+.36*saturate(dot(n,normalize(float3(-.45,.7,.52))));
                    col*=orient*(float3(.29,.36,.50)+spill*.7)*i.ambient.x+ApexHeadlight(p,n)+float3(1,.61,.29)*i.ambient.y;
                    if(_Surface>4.5) {
                        float2 grid=p.xz/3.2;
                        float2 joint=abs(frac(grid+.5)-.5)/max(fwidth(grid),.001);
                        col*=1-.18*saturate(1-min(joint.x,joint.y));
                    }
                    float emission=i.ink.a*smoothstep(.63,.97,max(i.ink.r,max(i.ink.g,i.ink.b)));
                    col+=MarinaLinear(i.ink.rgb)*emission*2.1;
                }
                return MarinaOutput(col,p);
            }
            ENDHLSL
        }
        UsePass "Apex/Marina District/StreetShadow"
    }
}

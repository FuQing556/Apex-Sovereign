Shader "Apex/Marina Night" {
    Properties {
        _Surface ("0 architecture, 1 road, 2 bay, 3-4 LED, 5 paving, 6 storefront, 7 sign", Float) = 0
        _Artwork ("Architectural or advertising artwork", 2D) = "gray" {}
        _Aggregate ("Asphalt aggregate", 2D) = "gray" {}
        _WearSurvey ("Rubber, repair patches, moisture and sealed joints", 2D) = "gray" {}
        [NoScaleOffset] _MediaSources ("Visible media facades along the racing line", 2D) = "black" {}
        [NoScaleOffset] _AsphaltRelief ("Aggregate face slope (RG) and exposure (B)", 2D) = "gray" {}
        [HideInInspector] _LandingLight ("Ferry landing light", Vector)=(0,0,0,0)
        [HideInInspector] _ChannelLightA ("Inner channel light", Vector)=(0,0,0,0)
        [HideInInspector] _ChannelLightB ("Outer channel light", Vector)=(0,0,0,0)
        [HideInInspector][NoScaleOffset] _ChannelSignals ("Nearby channel markers", 2D)="black" {}
        [HideInInspector] _ChannelRange ("Channel reflection bounds", Vector)=(0,0,0,0)
        [HideInInspector] _InnerBuoyTiming ("Inner buoy period phase duration", Vector)=(3,.4,.65,0)
        [HideInInspector] _OuterBuoyTiming ("Outer buoy period phase duration", Vector)=(4,1.9,.7,0)
        [HideInInspector] _WheelLights ("Observation wheel", Vector)=(0,0,0,0)
        [HideInInspector] _BlueDome ("West concert hall eaves", Vector)=(0,0,0,0)
        [HideInInspector] _RoseDome ("East concert hall eaves", Vector)=(0,0,0,0)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma shader_feature_local_vertex _ MARINA_FLYER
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
            #include "MarinaMediaReflection.hlsl"
            float _MarinaEconomyRain;
            #include "MarinaSignalPulse.hlsl"
            #if defined(MARINA_FLYER)
            #include "MarinaFlyerMotion.hlsl"
            #endif
            TEXTURE2D(_Artwork); SAMPLER(sampler_Artwork);
            TEXTURE2D(_Aggregate); SAMPLER(sampler_Aggregate);
            TEXTURE2D(_WearSurvey); SAMPLER(sampler_WearSurvey);
            TEXTURE2D(_MarinaPuddleMap);
            float4 _MarinaPuddleUV,_MarinaPuddleLevel,_MarinaPuddleProfile;
            TEXTURE2D(_ChannelSignals);
            TEXTURE2D(_MediaSources);
            TEXTURE2D(_AsphaltRelief); SAMPLER(sampler_AsphaltRelief);
            CBUFFER_START(UnityPerMaterial)
            float _Surface;
            float4 _MediaSources_TexelSize;
            float4 _LandingLight,_ChannelLightA,_ChannelLightB;
            float4 _ChannelRange,_ChannelSignals_TexelSize;
            float4 _InnerBuoyTiming,_OuterBuoyTiming;
            float4 _WheelLights,_BlueDome,_RoseDome;
            CBUFFER_END
            float4 _MarinaYachtWakeA,_MarinaYachtWakeB;
            float4 _MarinaLinerWake,_MarinaCargoWake;
            float StandingWater(float3 world) {
                float2 uv=(world.xz-_MarinaPuddleUV.xy)*_MarinaPuddleUV.zw;
                float2 border=_MarinaPuddleLevel.yz;
                if(any(uv<border) || any(uv>=1-border))return 0;
                // The rain atlas also contains roof/road altitude. Interpolating
                // all three channels together matches a tyre's ground sample.
                float3 cell=SAMPLE_TEXTURE2D_LOD(_MarinaPuddleMap,sampler_LinearClamp,uv,0).rgb;
                float height=_MarinaPuddleLevel.x+dot(cell.rg,float2(255,255.0/256.0));
                float pool=smoothstep(_MarinaPuddleProfile.x,_MarinaPuddleProfile.y,cell.b);
                return pool*(1-smoothstep(_MarinaPuddleProfile.z,_MarinaPuddleProfile.w,abs(world.y-height)));
            }
            float HarbourGlint(float4 source,float3 waterPosition,float3 eye,float3 normal) {
                float3 delta=source.xyz-waterPosition;
                float d2=max(dot(delta,delta),.04);
                float3 halfVector=normalize(delta*rsqrt(d2)+eye+float3(0,.001,0));
                float nDotH=saturate(dot(normal,halfVector));
                return source.w*(.22*pow(nDotH,28)+2.4*pow(nDotH,210))/(1+.00078*d2);
            }
            float3 ChannelReflections(float3 p,float3 eye,float3 normal){
                float cell=(p.x-_ChannelRange.x)*_ChannelRange.y;
                float3 reflected=0;
                if(cell>=0 && cell<_ChannelSignals_TexelSize.z && _ChannelRange.w>0){
                    [loop]for(int k=0;k<(int)_ChannelRange.w;k++){
                        float4 lamp=LOAD_TEXTURE2D(_ChannelSignals,int2((int)cell,k));
                        if(abs(lamp.w)<.5)break;
                        float2 delta=lamp.xz-p.xz;
                        float weight=saturate(1-dot(delta,delta)/(_ChannelRange.z*_ChannelRange.z));
                        if(weight>0){
                            bool port=lamp.w<0;
                            float3 timing=port?_OuterBuoyTiming.xyz:_InnerBuoyTiming.xyz;
                            float flash=MarinaBuoyPulse(_Time.y+abs(lamp.w)-1,timing);
                            float3 tint=port?float3(1,.035,.018):float3(.025,.92,.13);
                            reflected+=tint*flash*smoothstep(0,.64,weight)*HarbourGlint(float4(lamp.xyz,1),p,eye,normal);
                        }
                    }
                }
                return reflected;
            }
            // Angular footprint of a lit facade reflected in the local wave facet.
            // Broader than a buoy lamp and fades as its apparent size decreases.
            float WaterfrontReflection(float4 source,float3 p,float3 reflected,float width,float height) {
                float3 toSource=source.xyz-p;
                float d=max(length(toSource),1);
                float3 toward=toSource/d;
                float3 horizontal=normalize(float3(toward.z+.00001,0,-toward.x));
                float3 vertical=cross(toward,horizontal);
                float2 deviation=float2(dot(reflected,horizontal),dot(reflected,vertical));
                float2 extent=float2(width,height)/(d+1)+float2(.024,.055);
                float2 scaled=deviation/extent;
                return source.w*saturate(dot(toward,reflected))*exp2(-2*dot(scaled,scaled))/(1+.000014*d*d);
            }
            // Filter each train at its own oblique pixel footprint. Long swells
            // remain visible past the moorings after short wind chop has averaged out.
            float2 WaterSlope(float2 axis,float phase,float steepness){
                return axis*(steepness*cos(phase)*(1-smoothstep(.72,3.14,fwidth(phase))));
            }
            float YachtWake(float4 yacht,float2 xy){
                float2 offset=xy-yacht.xy,heading=yacht.zw;
                float aft=-dot(offset,heading);
                float abeam=abs(dot(offset,float2(-heading.y,heading.x)));
                float crest=abeam-max(0,aft-3)*.24-.85;
                float aa=clamp(fwidth(crest)*.6,.32,2.5);
                float lip=1-smoothstep(.24,.32+aa,abs(crest));
                return lip*smoothstep(3,7,aft)*(1-smoothstep(10,31,aft))*dot(heading,heading);
            }
            float ShipWake(float4 stern,float2 xy){
                float2 offset=xy-stern.xy,heading=stern.zw;
                float aft=-dot(offset,heading);
                float abeam=abs(dot(offset,float2(-heading.y,heading.x)));
                float width=4.5+.21*aft;
                float edge=abs(abeam-width);
                float feather=clamp(fwidth(edge),.8,4);
                float foam=1-smoothstep(1,2+feather,edge);
                float screws=(1-smoothstep(2,6,abs(abeam-3)))*(1-smoothstep(5,30,aft));
                return (foam+.56*screws)*smoothstep(-1,5,aft)*(1-smoothstep(24,82,aft))*dot(heading,heading);
            }
            struct In { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; float2 shelter:TEXCOORD2;
                #if defined(MARINA_FLYER)
                float4 wheel:TEXCOORD3;
                #endif
            };
            struct Out { float4 clip:SV_POSITION; float3 w:TEXCOORD0; half4 ink:COLOR; float2 uv:TEXCOORD1; float3 normal:TEXCOORD2; half2 ambient:TEXCOORD3; };
            Out Vert(In i) {
                Out o;
                #if defined(MARINA_FLYER)
                MarinaFlyerPose(i.positionOS.xyz,i.normalOS,i.wheel);
                #endif
                o.w=TransformObjectToWorld(i.positionOS.xyz);
                o.clip=TransformWorldToHClip(o.w);
                o.normal=TransformObjectToWorldNormal(i.normalOS);
                o.ink=i.color; o.uv=i.uv;
                o.ambient=_Surface<-.5?half2(1,0):half2(1-.72*saturate(i.shelter.x),i.shelter.y);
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
                    if(_Surface>7.5) {
                        // The display has a dark LED substrate, bright primaries and
                        // broad midtones. No white pedestal between neighbouring panels.
                        float peak=max(image.r,max(image.g,image.b));
                        float emission=1.3+1.35*smoothstep(.11,.75,peak);
                        col=image*emission+.006*MarinaSpill(p.xz);
                    } else if (_Surface>5.5 && _Surface<6.5) {
                        // Interiors emit light; dark shutter/door frames keep their painted finish.
                        col=image*(.28*i.ambient.x+1.70*smoothstep(.08,.7,luma))+.028*MarinaSpill(p.xz)*i.ambient.x;
                        col+=float3(.012,.044,.061)*pow(1-saturate(abs(dot(n,eye))),3);
                    } else {
                        float scan=i.uv.y*190;
                        float grille=1-.065*(.5+.5*cos(scan*6.283))*saturate(1-fwidth(scan)*2);
                        float peak=max(image.r,max(image.g,image.b));
                        float chroma=peak-min(image.r,min(image.g,image.b));
                        col=image*grille*(.87+1.24*smoothstep(.17,.80,peak)+2.1*smoothstep(.14,.68,chroma))+.001;
                    }
                } else if (_Surface<1.5 && _Surface>.5) {
                    float2 xy=p.xz;
                    float4 survey=SAMPLE_TEXTURE2D(_WearSurvey,sampler_WearSurvey,float2(i.uv.x,i.uv.y/4450.0));
                    float rubber=survey.r,repair=survey.g,wet=survey.b,tar=survey.a;
                    float2 tex=xy*.54;
                    // At a grazing angle a distant pixel covers a long strip of pavement.
                    // Average those unresolved stone faces before evaluating their highlights.
                    float farRoad=smoothstep(21,39,distance(p,_WorldSpaceCameraPos));
                    float fineMip=1.7*farRoad;
                    float3 chippings=SAMPLE_TEXTURE2D_BIAS(_Aggregate,sampler_Aggregate,tex,fineMip).rgb;
                    #if defined(UNITY_COLORSPACE_GAMMA)
                    chippings=SRGBToLinear(chippings);
                    #endif
                    float3 chip=SAMPLE_TEXTURE2D_BIAS(_AsphaltRelief,sampler_AsphaltRelief,tex,fineMip).rgb;
                    // The first sample resolves individual stones. Rotated clusters retain
                    // the coarser paving texture visible a few car lengths ahead. Both
                    // are world-anchored mipmapped signals, including their specular masks.
                    float2x2 turn=float2x2(.8,-.6,.6,.8);
                    float3 cluster=SAMPLE_TEXTURE2D_BIAS(_AsphaltRelief,sampler_AsphaltRelief,
                        mul(turn,xy)*.081+float2(.31,.17),.85*farRoad).rgb;
                    float2 slope=(2*chip.rg-1)*lerp(1,.08,farRoad)
                        +.34*mul(2*cluster.rg-1,turn)*lerp(1,.42,farRoad);
                    slope*=1-.43*rubber-.29*repair;
                    float exposed=lerp(.65*chip.b+.35*cluster.b,.5+.16*(cluster.b-.5),farRoad);
                    // Wet pores darken first; a connected reflective film only forms
                    // in wetter depressions. Raised chips interrupt the reflected lamp.
                    float catchment=smoothstep(.07,.72,wet+.12*(.5-cluster.b));
                    wet=saturate(wet+_MarinaRainAmount*(.11+.31*catchment)*(1-.44*exposed));
                    float damp=saturate(wet*1.32);
                    float waterFilm=smoothstep(.42,.82,wet+.22*(.5-exposed));
                    if(_MarinaRainAmount>0 && _MarinaPuddleUV.z>0){
                        // Damp chippings retain their sheen; a pool fills the
                        // valleys between them and resolves a coherent reflection.
                        float pool=StandingWater(p);
                        waterFilm=lerp(waterFilm,lerp(waterFilm*.42,1,pool),_MarinaRainAmount);
                    }
                    float3 spill=MarinaSpill(xy);
                    float3 coarse=float3(.020,.023,.027)+chippings*float3(.83,.86,.89);
                    float3 fresh=float3(.013,.016,.019)+chippings*.47;
                    float3 base=lerp(coarse,fresh,repair)*lerp(.86,1.22,cluster.b)
                        *lerp(.84,.39,damp)*(1-.26*rubber)*(1-.44*tar);
                    // Shadow map occludes direct light at contact even under the unlit emissive scenery.
                    float sun=GetMainLight(TransformWorldToShadowCoord(p)).shadowAttenuation;
                    float3 grainNormal=normalize(n+float3(slope.x,0,slope.y)*.46);
                    col=base*((float3(.082,.094,.113)+spill*(.67+.30*sun))*(.54+.46*sun)+ApexHeadlight(p,grainNormal));
                    float3 tangent=normalize(float3(ddy(i.uv.x)*ddx(p.x)-ddx(i.uv.x)*ddy(p.x),0,ddy(i.uv.x)*ddx(p.z)-ddx(i.uv.x)*ddy(p.z))+float3(.000001,0,0));
                    float fres=pow(1-saturate(eye.y),3);
                    float2 coatSlope=slope*lerp(.32,.095,waterFilm);
                    float3 coatNormal=normalize(n+float3(coatSlope.x,0,coatSlope.y));
                    float3 lens=normalize(eye-2*float3(coatSlope.x,0,coatSlope.y));
                    float roughness=clamp(lerp(.75,.29,waterFilm)+.12*(exposed-.5)-.055*repair-.065*tar+.075*farRoad,.20,.89);
                    float3 reflected=reflect(-eye,coatNormal);
                    float3 skyline=GlossyEnvironmentReflection(reflected,p,roughness,1,GetNormalizedScreenSpaceUV(i.clip));
                    col+=skyline*(.025+.74*fres)*lerp(.12,.88,waterFilm);
                    bool economy=_MarinaEconomyRain>.5;
                    if(waterFilm>(economy?.15:.035) && _MediaSources_TexelSize.z>4){
                        int cell=min((int)(i.uv.y/4450.0*_MediaSources_TexelSize.z),(int)_MediaSources_TexelSize.z-1);
                        float mip=lerp(6.3,3.6,waterFilm)+.80*farRoad;
                        float3 signage=MarinaReflectedMedia(_MediaSources,TEXTURE2D_ARGS(_Artwork,sampler_Artwork),cell,0,p,reflected,mip);
                        if(!economy)signage+=MarinaReflectedMedia(_MediaSources,TEXTURE2D_ARGS(_Artwork,sampler_Artwork),cell,3,p,reflected,mip);
                        col+=signage*(.13+.92*fres)*waterFilm*waterFilm;
                    }
                    if(_MarinaLampCount>0) {
                        int id=(int)floor(i.uv.y/32);
                        float3 sheen=0;
                        [unroll] for(int k=-1;k<=1;k++)
                            sheen+=MarinaGlint(MarinaEmitter(id+k,0),p,lens,tangent,waterFilm,1-exposed);
                        if(!economy){
                            sheen+=MarinaGlint(MarinaEmitter(id-2,0),p,lens,tangent,waterFilm,1-exposed);
                            sheen+=MarinaGlint(MarinaEmitter(id+2,0),p,lens,tangent,waterFilm,1-exposed);
                            sheen+=MarinaGlint(MarinaEmitter(id,1),p,lens,tangent,waterFilm,1-exposed);
                            sheen+=MarinaGlint(MarinaEmitter(id,2),p,lens,tangent,waterFilm,1-exposed);
                        }
                        col+=sheen*(.25+.80*fres)*lerp(.48,.93,waterFilm)*(.45+.55*sun);
                    }
                    // Keep large grazing highlights below the luminance of the nearby
                    // fixture. The shoulder preserves hue and leaves dark asphalt intact.
                    float reflectedLuma=dot(col,float3(.2126,.7152,.0722));
                    col/=1+farRoad*3.2*max(0,reflectedLuma-.085);
                } else if (_Surface>1.5 && _Surface<2.5) {
                    float2 xy=p.xz;
                    float t=_Time.y;
                    float warp=sin(dot(xy,float2(.054,-.033))+t*.19);
                    float swell=dot(xy,float2(.295,.255))+warp*.87-t*.74;
                    float crossing=dot(xy,float2(.22,-.68))-.54*sin(swell*.54)+t*1.05;
                    float chop=dot(xy,float2(1.43,.93))+warp*1.66-t*1.58;
                    float capillary=dot(xy,float2(-1.24,2.70))+.82*sin(crossing*.81)+t*2.34;
                    float2 slope=WaterSlope(float2(.76,.65),swell,.091)
                        +WaterSlope(float2(.31,-.95),crossing,.064)
                        +WaterSlope(float2(.84,.54),chop,.048)
                        +WaterSlope(float2(-.42,.91),capillary,.028+.023*_MarinaRainAmount);
                    float3 wn=normalize(float3(-slope.x,1,-slope.y));
                    float3 refl=reflect(-eye,wn);
                    float fres=.025+.975*pow(1-saturate(dot(wn,eye)),5);
                    float openSky=smoothstep(-.05,.36,refl.y);
                    float tide=.5+.5*sin(swell+.42*sin(crossing));
                    float3 body=lerp(float3(.003,.024,.043),float3(.007,.075,.088),tide);
                    float3 skyline=GlossyEnvironmentReflection(refl,p,.105,1,GetNormalizedScreenSpaceUV(i.clip));
                    // Split the low horizon and the blue vault. Break up reflections at
                    // their wave normals instead of drawing horizontal window stripes.
                    float3 reflected=lerp(float3(.012,.041,.068),float3(.044,.155,.239),openSky);
                    reflected+=min(skyline,float3(2.5,2.5,2.5))*float3(.36,.49,.64);
                    col=lerp(body,reflected,fres);
                    col+=float3(.26,.41,.57)*pow(saturate(dot(refl,normalize(float3(-.50,.32,-.70)))),100);
                    col+=float3(1,.55,.19)*HarbourGlint(_LandingLight,p,eye,wn)
                        +float3(.025,.92,.13)*MarinaBuoyPulse(_Time.y,_InnerBuoyTiming.xyz)*HarbourGlint(_ChannelLightA,p,eye,wn)
                        +float3(1,.035,.018)*MarinaBuoyPulse(_Time.y,_OuterBuoyTiming.xyz)*HarbourGlint(_ChannelLightB,p,eye,wn)
                        +ChannelReflections(p,eye,wn);
                    col+=fres*(float3(.036,.41,.81)*WaterfrontReflection(_WheelLights,p,refl,39,63)
                        +float3(.03,.52,.91)*WaterfrontReflection(_BlueDome,p,refl,19,5)
                        +float3(.88,.046,.32)*WaterfrontReflection(_RoseDome,p,refl,19,5));
                    float wake=YachtWake(_MarinaYachtWakeA,xy)+YachtWake(_MarinaYachtWakeB,xy);
                    wake+=.86*(ShipWake(_MarinaLinerWake,xy)+ShipWake(_MarinaCargoWake,xy));
                    col+=float3(.048,.102,.118)*wake*(.36+.64*tide);
                } else {
                    float3 spill=MarinaSpill(p.xz)*exp(-max(0,p.y-4)*.045);
                    float orient=.58+.36*saturate(dot(n,normalize(float3(-.45,.7,.52))));
                    col*=orient*(float3(.044,.061,.095)+spill*.60)*i.ambient.x+ApexHeadlight(p,n)+float3(1,.61,.29)*i.ambient.y;
                    if(_Surface>4.5) {
                        float2 grid=p.xz/3.2;
                        float2 joint=abs(frac(grid+.5)-.5)/max(fwidth(grid),.001);
                        col*=1-.18*saturate(1-min(joint.x,joint.y));
                    }
                    float emission=i.ink.a*smoothstep(.63,.97,max(i.ink.r,max(i.ink.g,i.ink.b)));
                    float chroma=max(i.ink.r,max(i.ink.g,i.ink.b))-min(i.ink.r,min(i.ink.g,i.ink.b));
                    col+=MarinaLinear(i.ink.rgb)*emission*(2.1+2.7*smoothstep(.33,.62,chroma));
                }
                return MarinaOutput(col,p);
            }
            ENDHLSL
        }
        UsePass "Apex/Marina District/StreetShadow"
        UsePass "Apex/Marina District/CityDepth"
        UsePass "Apex/Marina District/CityDepthNormals"
    }
}

Shader "Apex/Marina District" {
    Properties { _OfficeWindows ("Night office bays and mullions",2D)="gray" {} }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MarinaLighting.hlsl"
            TEXTURE2D(_OfficeWindows); SAMPLER(sampler_OfficeWindows);
            struct Input {float4 pos:POSITION;float3 normal:NORMAL;half4 ink:COLOR;float2 uv:TEXCOORD0;float2 shelter:TEXCOORD2;};
            struct Vary {
                float4 clip:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1;
                half4 ink:COLOR; float style:TEXCOORD2; half visibility:TEXCOORD3;
                half4 district:TEXCOORD4; half3 accent:TEXCOORD5;
            };
            // Adjacent blocks share a lighting programme. The masonry finish
            // selects the tenant's variation, continuous across adjoining walls.
            void DistrictColours(float2 world,half3 ink,out half4 district,out half3 accent){
                float finish=MarinaHash(round(ink.rg*255.0)+float2(ink.b*27.0,13));
                float coast=sin(dot(world,float2(.0091,.0056))+.6)+.44*sin(dot(world,float2(-.0034,.0112)));
                float cool=smoothstep(-.37,.38,coast+(finish-.5)*.75);
                float peacock=smoothstep(.32,.93,sin(dot(world,float2(.0066,-.0098))+.5))*(.62+.38*finish);
                float amber=smoothstep(.48,.97,cos(dot(world,float2(.0123,.0041))-.38))*smoothstep(.36,.81,finish);
                float3 sapphire=lerp(float3(.033,.18,1.26),float3(.006,.96,.65),peacock);
                float3 orchid=lerp(float3(1.22,.025,.39),float3(.48,.057,1.15),finish*.91);
                float3 bloomColour=lerp(orchid,sapphire,cool);
                float3 secondary=lerp(lerp(float3(.046,.71,1.18),float3(1.13,.34,.034),amber),float3(1.13,.038,.46),cool);
                district=half4(bloomColour,finish);
                accent=secondary;
            }
            Vary Vert(Input v) {
                Vary o;o.w=TransformObjectToWorld(v.pos.xyz);o.clip=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(v.normal);o.style=v.uv.y;o.ink=v.ink;o.visibility=1-.72*saturate(v.shelter.x);
                DistrictColours(o.w.xz,v.ink.rgb,o.district,o.accent);
                return o;
            }
            float TenantLight(float2 group,float facade){
                // Some whole storeys are closed. Within a floor the neighbouring
                // bays belong to the same suite and switch on/off together.
                float floorOpen=step(.22,MarinaHash(float2(group.y,facade+83)));
                float suiteOpen=step(.37,MarinaHash(group+float2(facade,31)));
                return floorOpen*suiteOpen;
            }
            float Occupancy(float2 bays,float2 fw,float facade){
                float2 groupSize=float2(3.0,2.0);
                float2 g=bays/groupSize-.5,base=floor(g);
                float2 edge=min(.50,max(.012,fw/groupSize*.50));
                float2 blend=smoothstep(.5-edge,.5+edge,frac(g));
                float a=lerp(TenantLight(base,facade),TenantLight(base+float2(1,0),facade),blend.x);
                float b=lerp(TenantLight(base+float2(0,1),facade),TenantLight(base+1,facade),blend.x);
                return lerp(a,b,blend.y);
            }
            float ClubLevel(float y,float base,float fw){
                float aa=clamp(fw*.48,.012,1.0);
                return smoothstep(base-aa,base+aa,y)-smoothstep(base+1-aa,base+1+aa,y);
            }
            // Fraction of a screen pixel covered by a periodic light strip.
            // Integrating before shading keeps a subpixel luminaire from sparkling.
            float FixtureCoverage(float bay,float footprint,float start,float width){
                float2 ends=bay+float2(-.5,.5)*footprint;
                float2 areas=floor(ends)*width+clamp(frac(ends)-start,0,width);
                return saturate((areas.y-areas.x)/footprint);
            }
            half4 Frag(Vary i):SV_Target {
                float3 n=normalize(i.n),eye=GetWorldSpaceNormalizeViewDir(i.w);
                float3 zenith=float3(.105,.15,.23);
                float3 spill=MarinaSpill(i.w.xz)*exp(-max(0,i.w.y-4)*.055);
                float orient=.65+.28*saturate(dot(n,normalize(float3(-.4,.6,.7))));
                float3 stucco=MarinaLinear(i.ink.rgb)*(orient*(zenith+spill*.72)*i.visibility+ApexHeadlight(i.w,n));
                float3 col=stucco;
                if(i.style>.5 && abs(n.y)<.4) {
                    bool glass=i.style<1.5,workshop=i.style>3.5;
                    float3 side=float3(n.z,0,-n.x);
                    float seed=floor(dot(i.w.xz,n.xz)*.23);
                    float2 bay=float2(dot(i.w,side)/(workshop?5.8:glass?3.1:3.45),i.w.y/(workshop?5.5:glass?3.55:3.15));
                    float2 edge=abs(frac(bay)-.5), id=floor(bay);
                    float2 fw=max(fwidth(bay),.002);
                    float2 extent=float2(glass?.49:.365,workshop?.17:glass?.47:.325);
                    float2 window=1-smoothstep(extent-fw*.55,extent+fw*.55,edge);
                    float floorChange=MarinaHash(float2(id.y,seed));
                    float frontage=MarinaHash(float2(seed,23));
                    float angle=dot(eye,side)/max(abs(dot(n,eye)),.36);
                    float2 layout=float2(6,4);
                    float2 tile=frac(bay);
                    float inside=smoothstep(.015,.10,min(tile.x,1-tile.x));
                    float2 motion=float2(clamp(angle,-1.5,1.5)*.083,-eye.y*.078)*inside;
                    float2 shift=float2(floor(6*floorChange),floor(4*frontage));
                    float2 imageUV=(bay+shift+motion)/layout;
                    float3 room=SAMPLE_TEXTURE2D_GRAD(_OfficeWindows,sampler_OfficeWindows,imageUV,ddx(bay)/layout,ddy(bay)/layout).rgb;
                    #if defined(UNITY_COLORSPACE_GAMMA)
                    room=SRGBToLinear(room);
                    #endif
                    float resolve=1-smoothstep(.24,1.00,max(fw.x,fw.y));
                    float occupied=Occupancy(bay,fw,seed);
                    float3 whiteBalance=lerp(float3(.80,.91,1.02),float3(1.09,.86,.68),frontage);
                    // The atlas already contains pools of desk light. A closed
                    // suite has no interior emission, regardless of its distance.
                    float3 interior=room*whiteBalance*(.78+floorChange*.46);
                    float roomValue=dot(room,float3(.22,.61,.17));
                    if(!workshop){
                        // Lift light already falling on desks and walls. Partitions
                        // keep the black levels in the photograph. The ceiling lamp
                        // sits behind the glazing and follows its existing parallax.
                        float officeHeight=smoothstep(10,17,i.w.y);
                        interior*=1+officeHeight*(.06+.28*smoothstep(.022,.18,roomValue));
                        float fixtureX=FixtureCoverage(bay.x+motion.x,fw.x,.27,.46);
                        float fixtureY=FixtureCoverage(bay.y+motion.y,fw.y,.71,.045);
                        float fixture=fixtureX*fixtureY*officeHeight*lerp(.22,.74,floorChange);
                        interior+=whiteBalance*fixture;
                    }
                    float fres=pow(1-saturate(abs(dot(n,eye))),3);
                    float3 glassTint=(float3(.0027,.0054,.0093)+spill*(.002+.006*fres))*i.visibility;
                    if(glass)glassTint+=min(1.25,GlossyEnvironmentReflection(reflect(-eye,n),i.w,.29,1,GetNormalizedScreenSpaceUV(i.clip)))*(.018+.12*fres);
                    // One specific sky lounge, with a possible second tenant high
                    // up. No repeating colour cycles, including on very tall towers.
                    float finish=i.district.a;
                    float first=2+floor(frontage*4.9);
                    float upper=first+7+floor(finish*7.9);
                    float club=ClubLevel(bay.y,first,fw.y)*step(.22,frontage);
                    float topClub=ClubLevel(bay.y,upper,fw.y)*step(.48,finish);
                    float suite=step(.30,MarinaHash(float2(floor(id.x/5)+seed,97)));
                    float active=saturate((club+topClub)*suite)*(workshop?.32:1);
                    float3 rgb=lerp(i.district.rgb,i.accent,.72*topClub);
                    float3 installed=interior*(.40+rgb*.51)+rgb*(.046+.40*sqrt(saturate(roomValue)));
                    float3 pane=glassTint+lerp(interior*occupied,installed,active);
                    float3 ink=MarinaLinear(i.ink.rgb);
                    float3 backing=float3(.011,.016,.023)+ink*.24;
                    stucco=backing*(orient*(zenith*.62+spill*.091)*i.visibility+ApexHeadlight(i.w,n)*.47);
                    float cove=pow(1-frac(bay.y+.50),2);
                    stucco+=rgb*.082*cove*active*i.visibility;
                    float coverage=lerp(extent.x*extent.y*4,window.x*window.y,resolve);
                    col=lerp(stucco,pane,coverage);
                    if(glass) {
                        float2 floorLine=abs(frac(bay+float2(0,.50))-.50);
                        float tram=1-smoothstep(.015,.04+fw.y,floorLine.y);
                        col+=rgb*tram*resolve*(.34*active);
                    }
                }
                col+=MarinaLinear(i.ink.rgb)*i.ink.a*1.25;
                return MarinaOutput(col,i.w);
            }
            ENDHLSL
        }
        Pass {
            Name "StreetShadow"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            ZWrite On
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            float4 ShadowVert(float3 position:POSITION,float3 normal:NORMAL):SV_POSITION {
                float3 p=TransformObjectToWorld(position);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDir=normalize(_LightPosition-p);
                #else
                float3 lightDir=_LightDirection;
                #endif
                float4 clip=TransformWorldToHClip(ApplyShadowBias(p,TransformObjectToWorldNormal(normal),lightDir));
                return ApplyShadowClamping(clip);
            }
            half4 ShadowFrag():SV_Target { return 0; }
            ENDHLSL
        }
    }
}

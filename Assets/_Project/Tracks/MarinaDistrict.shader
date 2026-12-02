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

            float ClubLevel(float y,float base,float fw){
                float aa=clamp(fw*.48,.012,1.0);
                return smoothstep(base-aa,base+aa,y)-smoothstep(base+1-aa,base+1+aa,y);
            }

            // Fraction of the pixel footprint covered by a lamp, curtain or mullion.
            float Band(float x,float footprint,float centre,float width){
                float2 ends=x+float2(-.5,.5)*footprint;
                float2 overlap=clamp(ends-centre+width*.5,0,width);
                return saturate((overlap.y-overlap.x)/footprint);
            }

            struct RoomView {
                float2 hitUV; // Position on the visible wall, floor or ceiling, in bay units.
                float depth;
                float sideWall,ceiling,floor;
            };
            RoomView TraceRoom(float2 front,float2 ray,float2 footprint){
                // Three perpendicular surfaces, all behind the front glass. Looking up
                // exposes the ceiling; looking along the street exposes the side reveal.
                float2 distanceToFace=(.5-sign(ray)*(front-.5))/max(abs(ray),.001);
                RoomView v;
                v.depth=min(1,min(distanceToFace.x,distanceToFace.y));
                v.hitUV=saturate(front+ray*v.depth);
                float blendWidth=clamp(max(footprint.x,footprint.y),.018,.28);
                float side=1-smoothstep(1-blendWidth,1+blendWidth,min(distanceToFace.x,distanceToFace.y));
                v.sideWall=side*(1-smoothstep(-blendWidth,blendWidth,distanceToFace.x-distanceToFace.y));
                v.ceiling=(side-v.sideWall)*step(0,ray.y);
                v.floor=side-v.sideWall-v.ceiling;
                return v;
            }

            float3 OccupiedRoom(RoomView v,float2 front,float2 blindRay,float2 id,float2 fw,float facade,float frontage,
                                bool office,bool workshop,float3 lounge,float loungeLevel,float height){
                // Apartments tend to lease single bays. Offices share tenants across
                // several neighbouring bays, and suites stay on the same storey.
                float floorPlan=MarinaHash(float2(id.y,facade+11));
                float suiteWidth=office?2+floor(floorPlan*4):1+floor(floorPlan*1.95);
                float suiteX=floor((id.x+floor(floorPlan*5))/suiteWidth);
                float2 suite=float2(suiteX+facade*1.37,id.y);
                float tenant=MarinaHash(suite+float2(47,13));
                float circuit=MarinaHash(suite+float2(19,82));
                float baySeed=MarinaHash(id+float2(facade+17,51));
                float open=step(office?.16:.11,floorPlan)*step(office?.42:.46,tenant);
                // Only a small subset of actual lighting circuits changes per minute.
                // Each circuit has its own phase. Signs and safety lighting stay steady.
                float cycle=116+123*circuit;
                float clock=frac(_Time.y/cycle+circuit+.33*floorPlan);
                float dimmer=smoothstep(.12,.12+1.4/cycle,clock)*(1-smoothstep(.61,.61+1.8/cycle,clock));
                float level=lerp(1,dimmer,step(.80,circuit));
                float occupancy=max(loungeLevel,open*level);
                float roomGain=lerp(.50,1.80,circuit*circuit)*lerp(.83,1.12,baySeed);
                float warmth=saturate(.51*frontage+.61*tenant+(office?-.22:.15));
                float3 white=lerp(float3(.77,.9,1.07),float3(1.20,.82,.53),warmth);
                float3 average=white*(office?.092:.076);
                float roomWeight=1-smoothstep(.80,1.75,max(fw.x,fw.y));
                // A whole dark suite or an unresolved block needs neither its atlas nor its blinds.
                UNITY_BRANCH if(occupancy<.0001 || roomWeight<=0)
                    return average*(.43*(1-roomWeight)*(workshop?.55:1));

                float2 layout=float2(6,4);
                float2 cell=floor(layout*float2(baySeed,MarinaHash(id+float2(31,facade-11))));
                float2 picture=lerp(.065,.935,v.hitUV);
                picture.x=lerp(picture.x,1-picture.x,step(.5,circuit));
                float2 uv=(cell+picture)/layout;
                float3 photo=SAMPLE_TEXTURE2D_GRAD(_OfficeWindows,sampler_OfficeWindows,uv,
                    float2(fw.x,0)/layout,float2(0,fw.y)/layout).rgb;
                #if defined(UNITY_COLORSPACE_GAMMA)
                photo=SRGBToLinear(photo);
                #endif
                float value=dot(photo,float3(.2126,.7152,.0722));
                float3 back=lerp(value.xxx,photo,.27)*white*1.85;
                // An identifiable bright core with a local pool on the soffit. A lit
                // suite may have a linear batten, a pendant, or only the lit back room.
                float pendant=step(office?.80:.44,circuit);
                float lampX=.32+.35*baySeed;
                float lampWidth=lerp(.44,.14,pendant);
                float sourceY=lerp(.81,.70,pendant);
                float lamp=Band(v.hitUV.x,fw.x,lampX,lampWidth)*Band(v.hitUV.y,fw.y,sourceY,lerp(.033,.088,pendant));
                float overhead=Band(v.hitUV.x,fw.x,lampX,lampWidth)*Band(v.depth,fw.y,.55,lerp(.084,.14,pendant));
                float nearLamp=exp2(-8*abs(v.hitUV.x-lampX)-4*abs(v.depth-.55));
                float3 walls=white*((.014+.11*v.depth)*v.sideWall+(.026+.23*nearLamp)*v.ceiling+
                                    (.009+.035*v.depth)*v.floor);
                float backFace=1-v.sideWall-v.ceiling-v.floor;
                float3 interior=back*backFace+walls;
                float fixture=(lamp*backFace+overhead*v.ceiling)*step(.36,baySeed)*smoothstep(6,13,height);
                interior+=white*(fixture*lerp(1.10,2.60,circuit));
                // Upper residential and hotel floors have shaded reading lights
                // and timber wall panels. Front desks and lobbies retain their open plan.
                UNITY_BRANCH if(!office && !workshop && id.y>=3 && tenant>.16 && loungeLevel<.5){
                    float2 wall=v.hitUV;
                    wall.x=lerp(wall.x,1-wall.x,step(.5,tenant));
                    float lampPos=.16+.15*baySeed;
                    float lampY=.45+.18*circuit;
                    float2 fromLamp=wall-float2(lampPos,lampY);
                    float glow=exp2(-7.5*abs(fromLamp.x)-4.5*abs(fromLamp.y));
                    float board=Band(wall.x,fw.x,.62,.66)*Band(wall.y,fw.y,.31,.36);
                    float3 plaster=lerp(float3(.095,.068,.050),float3(.105,.113,.116),frontage);
                    float3 oak=lerp(float3(.034,.019,.013),float3(.063,.042,.030),baySeed);
                    float3 furnishing=lerp(plaster,oak,board)*(.31+glow*1.45);
                    furnishing+=white*min(value,.19)*.11; // faint texture on plaster, below the practical
                    float shade=Band(wall.x,fw.x,lampPos,.12-.045*saturate(fromLamp.y*6+.5))
                                *Band(wall.y,fw.y,lampY,.155);
                    float ledge=Band(wall.y,fw.y,.508,.031)*Band(wall.x,fw.x,.64,.62);
                    float3 tungsten=lerp(float3(1,.60,.29),float3(1,.84,.59),circuit);
                    furnishing+=tungsten*(glow*.26+shade*(.68+.37*baySeed)+ledge*.17*step(.55,tenant));
                    interior=furnishing*backFace+tungsten*(v.ceiling*(.034+.054*v.depth)+
                            v.sideWall*(.023+.095*glow)+v.floor*.019);
                }
                // Accent lighting is confined to a cove behind the glazing. The
                // furnishings and the rest of the pane keep their own colour.
                float cove=Band(v.hitUV.y,fw.y,.89,.049)*backFace;
                interior+=lounge*loungeLevel*(.84*cove+.12*(v.ceiling+.45*v.sideWall)*nearLamp);
                // The shade runs between the glazing and the tenant. Its hem moves
                // against the rear furniture as the driver passes the building.
                float2 shadeUV=front+blindRay;
                float fabric=office?shadeUV.y:abs(shadeUV.x-.5)*2;
                float draw=lerp(.14,.82,frac(tenant*7.19+baySeed*.23));
                float shadeAA=office?fw.y:2*fw.x;
                float shade=smoothstep(draw-shadeAA*.55,draw+shadeAA*.55,fabric)
                            *step(.42,circuit)*step(.11,baySeed)*(workshop?0:1);
                float pitch=office?9:5;
                float fold=.5+.5*cos(fabric*pitch*6.2832)*(1-smoothstep(.12,.80,shadeAA*pitch));
                float transmitted=dot(back,float3(.21,.72,.07))*.17;
                float3 cloth=white*(.026+transmitted+.048*fold);
                interior=lerp(interior,cloth,shade*(office?.91:.96));
                float resolved=1-smoothstep(.32,1.05,max(fw.x,fw.y));
                return lerp(average*.43,lerp(average,interior,resolved)*occupancy*roomGain,
                            roomWeight)*(workshop?.55:1);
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
                    float2 baySize=float2(workshop?5.8:glass?3.1:3.45,workshop?5.5:glass?3.55:3.15);
                    float2 bay=float2(dot(i.w,side),i.w.y)/baySize;
                    float2 id=floor(bay);
                    float2 fw=max(fwidth(bay),.002);
                    float frontage=MarinaHash(float2(seed,23));
                    // Unitised curtain wall: glazing above an opaque slab cover.
                    // A hotel has a deeper punched opening and a structural pier.
                    float2 centre=float2(.5,glass?.56:.52);
                    float2 extent=float2(glass?.486:.365,workshop?.17:glass?lerp(.315,.399,frontage):.325);
                    float2 local=frac(bay)-centre;
                    float2 window=1-smoothstep(extent-fw*.5,extent+fw*.5,abs(local));
                    float2 tile=frac(bay);
                    float sight=max(abs(dot(n,eye)),.16);
                    float2 ray=-float2(dot(eye,side),eye.y)/(sight*baySize); // bay units per metre inwards
                    float inset=glass?lerp(.076,.18,frontage):workshop?.17:lerp(.23,.39,frontage);
                    float2 atGlass=local+ray*inset;
                    float2 clear=1-smoothstep(extent-fw*.5,extent+fw*.5,abs(atGlass));
                    float2 roomFW=fw/(2*extent);
                    float2 front=saturate(atGlass/(2*extent)+.5);
                    float2 roomRay=ray/(2*extent);
                    RoomView view=TraceRoom(front,roomRay*(glass?2.15:workshop?1.45:1.68),roomFW);

                    float first=2+floor(frontage*4.9);
                    float upper=first+7+floor(i.district.a*7.9);
                    float club=ClubLevel(bay.y,first,fw.y)*step(.22,frontage);
                    float topClub=ClubLevel(bay.y,upper,fw.y)*step(.48,i.district.a);
                    float suite=step(.37,MarinaHash(float2(floor(id.x/5)+seed,97)));
                    float active=saturate(club+topClub)*suite*(workshop?.32:1);
                    float3 accent=lerp(i.district.rgb,i.accent,.72*topClub);
                    float3 interior=OccupiedRoom(view,front,roomRay*.20,id,roomFW,seed,frontage,glass,workshop,accent,active,i.w.y);
                    float fres=pow(1-saturate(abs(dot(n,eye))),3);
                    float3 glassTint=(float3(.0034,.0061,.0104)+spill*(.003+.006*fres))*i.visibility;
                    // Reflect the locally baked streetscape, including in dark rooms.
                    // Slight deflection across each tempered sheet breaks the mirror
                    // at panel boundaries. Unresolved panes use a smooth shared normal.
                    float resolve=1-smoothstep(.22,.95,max(fw.x,fw.y));
                    float3 paneNormal=normalize(n+(side*(tile.x-.5)+float3(0,tile.y-.5,0))*(.044*resolve));
                    if(!workshop)glassTint+=min(2.2,GlossyEnvironmentReflection(reflect(-eye,paneNormal),i.w,glass?.16:.27,1,GetNormalizedScreenSpaceUV(i.clip)))*(.052+.36*fres);
                    float3 ink=MarinaLinear(i.ink.rgb);
                    float3 backing=glass?float3(.035,.052,.079)+ink*.26:float3(.025,.025,.028)+ink*.53;
                    float3 exteriorLight=orient*(zenith*.78+spill*.15)*i.visibility+ApexHeadlight(i.w,n)*.47;
                    stucco=backing*exteriorLight;
                    // Slab edge and folded flashing are opaque, separate from
                    // translucent blinds. Cold sky catches their upper bevel.
                    float slab=Band(tile.y,fw.y,.105,glass?.11:.055);
                    float drip=Band(tile.y,fw.y,.15,glass?.026:.015);
                    float post=Band(abs(local.x),fw.x,.487,glass?.042:.027);
                    float3 trim=lerp(float3(.019,.031,.047),ink*.39+.045,frontage)*exteriorLight;
                    stucco=lerp(stucco,trim,slab*resolve);
                    stucco+=(float3(.018,.026,.036)*drip+.008*post)*resolve*i.visibility;
                    float coverage=lerp(extent.x*extent.y*4,window.x*window.y,resolve);
                    float pane=lerp(1,clear.x*clear.y,resolve);
                    // A high view sees the shadowed soffit; looking down sees
                    // the sky-lit sill. The narrow reveal picks up light from inside.
                    float soffit=step(0,atGlass.y);
                    float3 reveal=stucco*(.72+(.69-soffit*.98)*(1-clear.y))+
                                  min(interior,.43)*(.12+.06*clear.y);
                    float mullion=Band(front.x,roomFW.x,.5,glass?.022:.030)*resolve;
                    float3 glazing=glassTint+interior*(1-.64*fres);
                    glazing=lerp(glazing,trim*.6+float3(.006,.008,.011),mullion);
                    col=lerp(stucco,lerp(reveal,glazing,pane),coverage);
                }
                col+=MarinaLinear(i.ink.rgb)*i.ink.a*1.25;
                return MarinaOutput(col,i.w);
            }
            ENDHLSL
        }
        Pass {
            Name "CityDepth"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MarinaDepthVert
            #pragma fragment MarinaDepthFrag
            #pragma shader_feature_local_vertex _ MARINA_FLYER
            #include "MarinaDepth.hlsl"
            ENDHLSL
        }
        Pass {
            Name "CityDepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MarinaDepthVert
            #pragma fragment MarinaNormalsFrag
            #pragma shader_feature_local_vertex _ MARINA_FLYER
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "MarinaDepth.hlsl"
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

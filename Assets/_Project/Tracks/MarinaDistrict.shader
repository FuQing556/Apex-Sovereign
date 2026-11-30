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
            struct Vary {float4 clip:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;half4 ink:COLOR;float style:TEXCOORD2;half visibility:TEXCOORD3;};
            Vary Vert(Input v) {
                Vary o;o.w=TransformObjectToWorld(v.pos.xyz);o.clip=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(v.normal);o.style=v.uv.y;o.ink=v.ink;o.visibility=1-.72*saturate(v.shelter.x);
                return o;
            }
            half4 Frag(Vary i):SV_Target {
                float3 n=normalize(i.n),eye=GetWorldSpaceNormalizeViewDir(i.w);
                float3 zenith=float3(.27,.34,.50);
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
                    float block=MarinaHash(float2(floor(id.x*.34)+seed,id.y));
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
                    float activity=lerp(.08,1.16,smoothstep(.24,.64,block*.63+floorChange*.37));
                    activity=lerp(.53,activity,resolve);
                    float3 whiteBalance=lerp(float3(.81,.99,1.12),float3(1.10,.93,.79),frontage);
                    float3 interior=(room+sqrt(max(room,0))*.23)*whiteBalance*(activity*1.65);
                    float fres=pow(1-saturate(abs(dot(n,eye))),3);
                    float3 glassTint=(float3(.009,.020,.033)+spill*(.035+.065*fres))*i.visibility;
                    if(glass)glassTint+=GlossyEnvironmentReflection(reflect(-eye,n),i.w,.26,1,GetNormalizedScreenSpaceUV(i.clip))*(.11+.35*fres);
                    float3 pane=glassTint+interior;
                    float coverage=lerp(extent.x*extent.y*4,window.x*window.y,resolve);
                    col=lerp(stucco,pane,coverage);
                    if(glass) {
                        float2 floorLine=abs(frac(bay+float2(0,.50))-.50);
                        float tram=1-smoothstep(.015,.04+fw.y,floorLine.y);
                        col+=lerp(float3(.019,.079,.101),float3(.13,.041,.066),frontage)*tram*resolve;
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

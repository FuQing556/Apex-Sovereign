Shader "Apex/Marina Precast Barrier" {
    Properties { _Concrete ("Cast concrete with rubber abrasion",2D)="gray"{} }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MarinaLighting.hlsl"
            TEXTURE2D(_Concrete); SAMPLER(sampler_Concrete);
            struct In {float3 pos:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};
            struct Out {float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;};
            Out Vert(In v) {
                Out o;o.p=TransformObjectToWorld(v.pos);o.clip=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(v.n);o.uv=v.uv;return o;
            }
            half4 Frag(Out i):SV_Target {
                float station=i.uv.x;
                // Rows close exactly at the lap seam. World-space metres keep caps and
                // panel gaps at the same scale on both tightly curved and straight sections.
                const float lengthM=4450.0/1096.0;
                float panel=floor(station/lengthM),u=frac(station/lengthM);
                float h=saturate(i.uv.y);
                float variation=MarinaHash(float2(panel,15));
                float2 photo=float2((station/lengthM)*.93+variation*.13,.025+h*.94);
                float isCap=step(.65,abs(i.n.y));
                photo=lerp(photo,i.p.xz*.33,isCap);
                float2 dx=ddx(float2(station*.93/lengthM,h*.94)),dy=ddy(float2(station*.93/lengthM,h*.94));
                dx=lerp(dx,ddx(i.p.xz*.33),isCap);dy=lerp(dy,ddy(i.p.xz*.33),isCap);
                float3 concrete=SAMPLE_TEXTURE2D_GRAD(_Concrete,sampler_Concrete,photo,dx,dy).rgb;
                #if defined(UNITY_COLORSPACE_GAMMA)
                concrete=SRGBToLinear(concrete);
                #endif
                float3 albedo=concrete*lerp(.76,.96,variation);
                float gap=min(u,1-u)*lengthM;
                float edgeAA=max(fwidth(station),.002);
                float joint=(1-smoothstep(.007,.018+edgeAA*.6,gap))*saturate(.064/edgeAA);
                albedo*=1-.63*joint;
                float face=1-isCap;
                // Two recessed inserts near the upper corners; no extra mesh instances.
                float2 bolt=float2(gap-.22,(h-.77)*1.15);
                float aa=max(length(fwidth(bolt)),.001);
                float radius=length(bolt);
                float boltMask=(1-smoothstep(.020,.026+aa*.5,radius))*saturate(.058/aa)*face;
                albedo=lerp(albedo,float3(.09,.095,.095)*(.62+.32*saturate(bolt.y*34)),boltMask*.8);
                float horizontal=max(abs((u-.17)*lengthM)-.052,abs(h-.83)-.019);
                float marker=(1-smoothstep(-.003,max(aa*.5,.003),horizontal))*face*
                    step(.5,frac(panel*.25+.11))*saturate(.10/aa);
                float3 head=ApexHeadlight(i.p,normalize(i.n));
                float3 spill=MarinaSpill(i.p.xz);
                float3 colour=albedo*(float3(.054,.073,.108)+spill*.58+head)*(1-.16*(1-h)*face);
                colour=lerp(colour,float3(.57,.25,.053)*(.48+spill+head*.81),marker*.82);
                return MarinaOutput(colour,i.p);
            }
            ENDHLSL
        }
        UsePass "Apex/Marina District/StreetShadow"
        UsePass "Apex/Marina District/CityDepth"
        UsePass "Apex/Marina District/CityDepthNormals"
    }
}

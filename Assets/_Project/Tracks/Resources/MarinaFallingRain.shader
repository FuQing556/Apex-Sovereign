Shader "Apex/Marina Falling Rain" {
    SubShader {
        Tags {"Queue"="Transparent-2" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True"}
        Pass {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../MarinaRainLight.hlsl"
            TEXTURE2D(_RainShelter); SAMPLER(sampler_RainShelter);
            float4 _RainShelterUV; // world minimum XZ and reciprocal map dimensions in metres
            float4 _RainGrid; // grid origin in cells, cell width, street elevation
            float4 _RainVelocity; // world metres/second; w is the exposure in seconds
            float4x4 _RainPreviousToCurrent;
            float _RainIntensity;
            struct Attributes {float3 site:POSITION; float2 corner:TEXCOORD0;};
            struct Varyings {float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR;};
            float4 Seeds(float3 id) {
                float4 q=frac(float4(id.x,id.y,id.z,id.x+id.z)*float4(.1031,.11369,.0973,.1099));
                q+=dot(q,q.wzxy+33.33);
                return frac((q.xxyz+q.yzzw)*q.zywx);
            }
            Varyings Vert(Attributes v) {
                Varyings o=(Varyings)0;
                // Spend part of the same mesh on drops near the doors and the road.
                // Both grids are snapped to world cells; neither follows the car's heading.
                bool low=v.site.y==0 || v.site.y==3 || v.site.y==6;
                float cellWidth=low?2.45:_RainGrid.z;
                float2 origin=low?floor(_WorldSpaceCameraPos.xz/cellWidth)-5:_RainGrid.xy;
                float2 cell=origin+v.site.xz;
                // Occasionally two nearby drops cross a light in succession.
                // Their separation gives a world-space wind reference as the camera passes.
                bool following=v.site.y==4 || v.site.y==8;
                float id=following?v.site.y-3:v.site.y;
                float4 seed=Seeds(float3(cell,id+1));
                float travel=low?5.8:17;
                float secondsPerFall=travel/-_RainVelocity.y;
                float delay=following?lerp(.029,.051,seed.w):0;
                float age=frac((_Time.y+delay)/secondsPerFall+seed.z)*secondsPerFall;
                // Centre the sampled footprint at street height for every wind direction.
                float referenceFall=low?3.5:10;
                float2 horizontal=(cell+seed.xy)*cellWidth+_RainVelocity.xz*(age-referenceFall/-_RainVelocity.y);
                if(following)horizontal+=(seed.yx-.5)*.18;
                float height=_RainGrid.w+(low?5.5:12)+_RainVelocity.y*age;
                if(!low)height+=travel*floor((_WorldSpaceCameraPos.y+11-height)/travel);
                float3 centre=float3(horizontal.x,height,horizontal.y);
                float3 toCamera=_WorldSpaceCameraPos-centre;
                float distanceSquared=dot(toCamera,toCamera);
                float4 centerClip=TransformWorldToHClip(centre);
                // Quickly discard the other sides of the *surrounding* field before
                // reading shelter and lighting. Turning around reveals those same drops.
                o.clip=float4(2,2,0,1);
                if(distanceSquared>(low?12.5*12.5:26*26) || centerClip.w<-.8 || any(abs(centerClip.xy)>centerClip.w*1.15+2))return o;
                float2 uv=(horizontal-_RainShelterUV.xy)*_RainShelterUV.zw;
                float2 packed=SAMPLE_TEXTURE2D_LOD(_RainShelter,sampler_RainShelter,uv,0).rg;
                float surface=_RainGrid.w-16+dot(packed,float2(255,255.0/256.0));
                if(height<=surface)return o;
                // Project both ends of a physical exposure. The same rain falls
                // past the lamp whatever gear or camera the driver has chosen.
                float3 previous=mul(_RainPreviousToCurrent,float4(centre-_RainVelocity.xyz*_RainVelocity.w,1)).xyz;
                float3 trail=previous-centre;
                float distanceM=sqrt(max(.0001,distanceSquared));
                float3 toward=toCamera/distanceM;
                float3 side=cross(toward,trail);
                side *= rsqrt(max(dot(side,side),.0001));
                float width=clamp(distanceM*.00092,low?.0055:.008,.032)*lerp(.82,1.2,seed.w);
                float3 position=centre+trail*(v.corner.y+.5)+side*v.corner.x*width;
                o.clip=TransformWorldToHClip(position);
                float visibility=smoothstep(.85,1.8,distanceM)*(1-smoothstep(low?9.0:21.0,low?12.5:26.0,distanceM));
                visibility*=smoothstep(0,.23,centre.y-surface)*smoothstep(.022,.065,age);
                visibility*=1-smoothstep(9,11,centre.y-_WorldSpaceCameraPos.y);
                o.uv=v.corner;
                o.color=half4(RainDisplay(RainRadiance(centre)), visibility*_RainIntensity*lerp(.37,.64,seed.w));
                return o;
            }
            half4 Frag(Varyings i):SV_Target {
                float along=i.uv.y+.5;
                float shape=(1-abs(i.uv.x))*smoothstep(0,.18,along)*(1-smoothstep(.18,1,along));
                return half4(i.color.rgb,saturate(shape)*i.color.a);
            }
            ENDHLSL
        }
    }
}

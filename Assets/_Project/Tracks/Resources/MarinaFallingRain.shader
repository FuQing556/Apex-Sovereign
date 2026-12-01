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
            TEXTURE2D(_RainShelter);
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
                Varyings o;
                float2 cell=_RainGrid.xy+v.site.xz;
                float4 seed=Seeds(float3(cell,v.site.y+1));
                const float travel=24;
                float secondsPerFall=travel/-_RainVelocity.y;
                float age=frac(_Time.y/secondsPerFall+seed.z)*secondsPerFall;
                float2 horizontal=(cell+seed.xy)*_RainGrid.z+_RainVelocity.xz*age;
                float height=_RainGrid.w+16+_RainVelocity.y*age;
                height+=travel*floor((_WorldSpaceCameraPos.y+16-height)/travel);
                float3 centre=float3(horizontal.x,height,horizontal.y);
                float2 table=clamp(floor(horizontal/_RainGrid.z)-_RainGrid.xy,0,16);
                float surface=LOAD_TEXTURE2D(_RainShelter,int2(table)).r;
                // Project both ends of a physical exposure. The same rain falls
                // past the lamp whatever gear or camera the driver has chosen.
                float3 previous=mul(_RainPreviousToCurrent,float4(centre-_RainVelocity.xyz*_RainVelocity.w,1)).xyz;
                float3 trail=previous-centre;
                float3 toward=GetWorldSpaceNormalizeViewDir(centre);
                float3 side=cross(toward,trail);
                side *= rsqrt(max(dot(side,side),.0001));
                float distanceM=distance(centre,_WorldSpaceCameraPos);
                float width=clamp(distanceM*.00072,.009,.045)*lerp(.75,1.25,seed.w);
                float3 position=centre+trail*(v.corner.y+.5)+side*v.corner.x*width;
                o.clip=TransformWorldToHClip(position);
                float visibility=smoothstep(.7,2.4,distanceM)*(1-smoothstep(29,34,distanceM));
                visibility*=smoothstep(0,.23,centre.y-surface)*smoothstep(.022,.065,age);
                visibility*=1-smoothstep(14,16,centre.y-_WorldSpaceCameraPos.y);
                o.uv=v.corner;
                o.color=half4(RainDisplay(RainRadiance(centre)), visibility*_RainIntensity*lerp(.24,.48,seed.w));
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

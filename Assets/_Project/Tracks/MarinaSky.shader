Shader "Apex/Marina Sky" {
    Properties { [NoScaleOffset] _CloudDecks("Harbour cloud density, shadow and cirrus", 2D) = "gray" {} }
    SubShader {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MarinaLighting.hlsl"
            TEXTURE2D(_CloudDecks); SAMPLER(sampler_CloudDecks);
            struct In {float4 vertex:POSITION;};
            struct Out {float4 clip:SV_POSITION;float3 dir:TEXCOORD0;};
            Out Vert(In v){Out o;o.clip=TransformObjectToHClip(v.vertex.xyz);o.dir=v.vertex.xyz;return o;}
            half4 Frag(Out i):SV_Target {
                float3 d=normalize(i.dir);
                float alt=max(d.y,0);
                float3 moonDir=normalize(float3(-.50,.32,-.70));
                float moonDistance=distance(d,moonDir);
                float horizon=exp(-alt*7);
                float3 base=lerp(float3(.00065,.0012,.0043),float3(.004,.0085,.020),horizon);
                // The two event precincts have visible pools under low cloud;
                // beyond their azimuths the cloud bank is lit by the moon.
                float pink=pow(saturate(dot(d.xz,normalize(float2(.80,-.60)))),19);
                float blue=pow(saturate(dot(d.xz,normalize(float2(-.78,.63)))),10);
                float violet=pow(saturate(dot(d.xz,normalize(float2(-.24,-.97)))),15);
                float3 city=pink*float3(.19,.013,.078)+blue*float3(.010,.042,.135)
                           +violet*float3(.035,.012,.058);
                base+=city*exp(-alt*17)*.082;
                float rain=_MarinaRainAmount;
                float2 wind=float2(.00016,-.00005)*_Time.y*(1+2.8*rain);
                float2 sheet=d.xz/(alt+.23);
                float cirrus=SAMPLE_TEXTURE2D(_CloudDecks,sampler_CloudDecks,sheet*.17-wind*.39+float2(.32,.43)).b;
                base+=smoothstep(.43,.80,cirrus)*smoothstep(.015,.22,alt)*float3(.0025,.0043,.010);
                float2 uv=sheet*.24+wind+float2(.64,.27);
                float2 field=SAMPLE_TEXTURE2D(_CloudDecks,sampler_CloudDecks,uv).rg;
                float cover=smoothstep(.33,.62,field.x)*smoothstep(-.055,.05,d.y);
                // A low rain deck crosses beneath the moonlit layer. Its gaps still
                // show the upper cloud silhouettes and glow from the waterfront.
                float lowDeck=SAMPLE_TEXTURE2D(_CloudDecks,sampler_CloudDecks,sheet*.12+wind*1.7).g;
                float overcast=rain*(.50+.48*smoothstep(.20,.72,lowDeck));
                cover=lerp(cover,1,overcast*smoothstep(-.07,.04,d.y));
                float litEdge=saturate(.28+(field.x-field.y)*2.5);
                float rim=smoothstep(.33,.47,field.x)*(1-smoothstep(.49,.65,field.x));
                float3 underside=float3(.0022,.0038,.0098)+city*exp(-alt*10)*(.026+rim*.69);
                float3 moonlight=float3(.022,.034,.061)*(.33+exp(-moonDistance*2.8));
                base=lerp(base,underside+moonlight*litEdge*(1-.50*overcast),cover);
                float moon=(1-smoothstep(.007,.009,moonDistance))*(1-cover*.98);
                base+=float3(.97,1.08,1.22)*moon*(1-.8*overcast)+float3(.030,.048,.088)*exp(-moonDistance*21)*(1-cover*.72);
                #if defined(UNITY_COLORSPACE_GAMMA)
                base=LinearToSRGB(base);
                #endif
                return half4(base,1);
            }
            ENDHLSL
        }
    }
}

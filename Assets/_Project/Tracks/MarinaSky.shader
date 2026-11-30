Shader "Apex/Marina Sky" {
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
            struct In {float4 vertex:POSITION;};
            struct Out {float4 clip:SV_POSITION;float3 dir:TEXCOORD0;};
            Out Vert(In v){Out o;o.clip=TransformObjectToHClip(v.vertex.xyz);o.dir=v.vertex.xyz;return o;}
            half4 Frag(Out i):SV_Target {
                float3 d=normalize(i.dir);
                float alt=max(d.y,0);
                float3 moonDir=normalize(float3(-.50,.32,-.70));
                float moonDistance=distance(d,moonDir);
                float3 zenith=float3(.0041,.009,.029);
                float3 horizon=float3(.022,.036,.077);
                float3 base=lerp(horizon,zenith,smoothstep(.015,.65,alt));
                float2 plane=d.xz/(alt+.24);
                float2 drift=float2(_Time.y*.00075,0);
                float2 uv=plane*1.52+drift;
                float density=.56*MarinaNoise(uv)+.28*MarinaNoise(uv*2.13+11.7)+.16*MarinaNoise(uv*4.33+29);
                float cloud=smoothstep(.38,.68,density)*smoothstep(-.04,.12,alt);
                float city=exp(-alt*5.6);
                float warm=pow(saturate(dot(d.xz,normalize(float2(.89,-.44)))),4);
                float3 cityLight=lerp(float3(.016,.065,.085),float3(.13,.046,.04),warm);
                float3 cloudLight=float3(.013,.023,.047)+cityLight*city;
                cloudLight+=float3(.060,.085,.12)*exp(-moonDistance*5);
                base=lerp(base,cloudLight,cloud*.84);
                float moon=(1-smoothstep(.009,.011,moonDistance))*(1-cloud*.92);
                base+=float3(.93,1.02,1.09)*moon+float3(.045,.069,.103)*exp(-moonDistance*22)*(1-cloud*.58);
                #if defined(UNITY_COLORSPACE_GAMMA)
                base=LinearToSRGB(base);
                #endif
                return half4(base,1);
            }
            ENDHLSL
        }
    }
}

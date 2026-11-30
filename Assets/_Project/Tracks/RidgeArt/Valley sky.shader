Shader "Apex/Valley Sky"
{
    Properties
    {
        [NoScaleOffset] _Panorama ("Afternoon panorama", 2D) = "gray" {}
        _Rotation ("Horizon rotation", Range(-180,180)) = -118
        _Exposure ("Exposure", Range(.25,2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Panorama); SAMPLER(sampler_Panorama);
            CBUFFER_START(UnityPerMaterial)
                float _Rotation, _Exposure;
            CBUFFER_END
            struct SkyVertexOutput { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            SkyVertexOutput SkyVertex(float4 position : POSITION)
            {
                SkyVertexOutput o;
                o.positionCS = TransformObjectToHClip(position.xyz);
                o.direction = position.xyz;
                return o;
            }
            half4 SkyFragment(SkyVertexOutput i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float2 uv = float2(frac(atan2(d.x,d.z)/(2*PI) + _Rotation/360), .5 + asin(clamp(d.y,-1,1))/PI);
                float2 dx=ddx(uv), dy=ddy(uv);
                // A wrapped longitude must select the same mip on both sides of the meridian.
                dx.x-=round(dx.x); dy.x-=round(dy.x);
                // Join the panorama's cloud banks across a small longitude overlap.
                // The second sample reaches exactly the first sample of the next revolution.
                const float overlap=.032;
                uv.x=overlap+(1-overlap)*uv.x;
                dx.x*=1-overlap; dy.x*=1-overlap;
                half3 colour=SAMPLE_TEXTURE2D_GRAD(_Panorama,sampler_Panorama,uv,dx,dy).rgb;
                if(uv.x>1-overlap)
                {
                    float2 adjacent=float2(uv.x-1+overlap,uv.y);
                    half3 next=SAMPLE_TEXTURE2D_GRAD(_Panorama,sampler_Panorama,adjacent,dx,dy).rgb;
                    colour=lerp(colour,next,smoothstep(1-overlap,1,uv.x));
                }
                return half4(colour*_Exposure, 1);
            }
            ENDHLSL
        }
    }
}

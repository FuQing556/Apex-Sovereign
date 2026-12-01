Shader "Apex/Marina Light Shaft" {
    Properties {
        _Scattering("Light scattering per metre", Vector)=(.024,.026,.033,0)
        _Length("Lit reach in metres", Float)=12
        _Lens("Lens radius / far radius", Range(.01,.5))=.12
    }
    SubShader {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Pass {
            Cull Front ZWrite Off ZTest Always Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Scattering;
                float _Lens,_Length;
            CBUFFER_END
            float _MarinaRainAmount;
            struct In { float3 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 clip:SV_POSITION;float3 world:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID };
            Out Vert(In i) {
                Out o;UNITY_SETUP_INSTANCE_ID(i);UNITY_TRANSFER_INSTANCE_ID(i,o);
                o.world=TransformObjectToWorld(i.positionOS);
                o.clip=TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Out i):SV_Target {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 eye=GetCameraPositionWS(), ray=normalize(i.world-eye);
                float3 origin=TransformWorldToObject(eye);
                float3 dir=mul((float3x3)GetWorldToObjectMatrix(),ray);
                float3 invDir=rcp(max(abs(dir),1e-7))*lerp(-1,1,step(0,dir));
                float3 a=(-.5-origin)*invDir,b=(.5-origin)*invDir;
                float3 nearBox=min(a,b),farBox=max(a,b);
                float entry=max(0,max(nearBox.x,max(nearBox.y,nearBox.z)));
                float leave=min(farBox.x,min(farBox.y,farBox.z));
                float depth=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.clip));
                float opaque=LinearEyeDepth(depth,_ZBufferParams)/max(.001,-mul((float3x3)UNITY_MATRIX_V,ray).z);
                float visible=max(0,min(leave,opaque)-entry);
                // Six midpoint samples integrate the actual chord through a
                // soft cone up to the first opaque pixel, including the car.
                float tau=0;
                [unroll] for(int j=0;j<6;j++) {
                    float3 p=origin+dir*(entry+visible*((j+.5)/6));
                    float t=saturate(p.y+.5);
                    float radius=.5*lerp(_Lens,1,t);
                    float radial=dot(p.xz,p.xz)/(radius*radius);
                    float section=saturate(1-radial);
                    tau+=section*section*(1-smoothstep(.48,1,t))/(1+6*t*t);
                }
                float range=100+_Length*4.3;
                float fade=1-smoothstep(range,range*1.65,entry);
                return half4(_Scattering.rgb*(tau*visible*(fade/6))*(1+.46*_MarinaRainAmount),0);
            }
            ENDHLSL
        }
    }
}

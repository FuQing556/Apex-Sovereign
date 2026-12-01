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
            #pragma shader_feature_local_fragment _ MARINA_LOW_BEAMS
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
                if(visible<=0) return 0;
                #if defined(MARINA_LOW_BEAMS)
                    // Two lenses share one shallow volume. Local +Z points towards the ground.
                    // The depth buffer clips the light against the bonnet, traffic and road.
                    float scatter=0;
                    [unroll] for(int k=0;k<4;k++){
                        float3 p=origin+dir*(entry+visible*((k+.5)*.25));
                        float t=saturate(p.y+.5);
                        float2 offsets=(p.x+float2(-.064,.064))/(.018+.41*t);
                        float vertical=p.z/(.044+.43*t);
                        float2 shape=saturate(1-offsets*offsets-vertical*vertical);
                        float cutoff=smoothstep(-.54,-.13,vertical);
                        scatter+=dot(shape,shape)*cutoff*(1-smoothstep(.28,1,t))/(1+9*t*t);
                    }
                    return half4(_Scattering.rgb*(scatter*visible*.25*_MarinaRainAmount),0);
                #else
                // Integrate only the air between the first volume face and the opaque surface.
                float tau=0;
                [unroll] for(int j=0;j<6;j++) {
                    float3 p=origin+dir*(entry+visible*((j+.5)/6));
                    float t=saturate(p.y+.5);
                    float radius=.5*lerp(_Lens,1,t);
                    float radial=dot(p.xz,p.xz)/(radius*radius);
                    float section=saturate(1-radial);
                    float wet=_MarinaRainAmount;
                    tau+=section*lerp(section,1,wet*.54)*
                         (1-smoothstep(lerp(.48,.65,wet),1,t))/(1+lerp(6,3.5,wet)*t*t);
                }
                float range=100+_Length*4.3;
                float fade=1-smoothstep(range,range*1.65,entry);
                float3 axis=normalize(TransformObjectToWorldDir(float3(0,1,0)));
                float intoLight=saturate(dot(axis,-ray));
                float wetGain=lerp(2.55,3.8,intoLight*intoLight);
                return half4(_Scattering.rgb*(tau*visible*(fade/6))*lerp(1,wetGain,_MarinaRainAmount),0);
                #endif
            }
            ENDHLSL
        }
    }
}

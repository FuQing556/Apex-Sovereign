Shader "Apex/Ridge Cloud Shelf" {
    Properties { [NoScaleOffset] _Density("Wind shear density", 2D)="gray"{} }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-30"}
        Pass {
            // Shade the exit surface, including rays starting inside the fog.
            Cull Front ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Density); SAMPLER(sampler_Density);
            float4 _ApexRidgeDawn,_ApexRidgeSun;
            struct Input {float3 pos:POSITION;float4 centre:TEXCOORD0;float4 shape:TEXCOORD1;};
            struct Surface {float4 clip:SV_POSITION;float3 world:TEXCOORD0;float4 centre:TEXCOORD1;float4 shape:TEXCOORD2;};
            Surface Vert(Input v){
                Surface o;
                o.world=TransformObjectToWorld(v.pos);o.clip=TransformWorldToHClip(o.world);
                o.centre=float4(TransformObjectToWorld(v.centre.xyz),v.centre.w);
                o.shape=v.shape;
                return o;
            }
            float3 IntoBank(float3 p,float2 axis,float3 radii){
                return float3(dot(p.xz,axis),p.y,dot(p.xz,float2(-axis.y,axis.x)))/radii;
            }
            float2 SliceUV(float slice,float2 p){
                return (float2(fmod(slice,8),floor(slice*.125))*68+2.5+frac(p)*64)/544;
            }
            half3 WindField(float3 p){
                float z=frac(p.z)*64,k=floor(z);
                half3 a=SAMPLE_TEXTURE2D_LOD(_Density,sampler_Density,SliceUV(k,p.xy),0).rgb;
                half3 b=SAMPLE_TEXTURE2D_LOD(_Density,sampler_Density,SliceUV(fmod(k+1,64),p.xy),0).rgb;
                return lerp(a,b,frac(z));
            }
            half4 Frag(Surface i):SV_Target{
                float3 eye=GetCameraPositionWS(),ray=normalize(i.world-eye);
                float s,c;sincos(i.shape.w,s,c);
                float3 local=IntoBank(eye-i.centre.xyz,float2(c,s),i.shape.xyz);
                float3 dir=IntoBank(ray,float2(c,s),i.shape.xyz);
                float a=dot(dir,dir),b=dot(local,dir),disc=b*b-a*(dot(local,local)-1);
                clip(disc);
                float root=sqrt(max(0,disc)),enter=max(0,(-b-root)/a),exit=(-b+root)/a;
                float rawDepth=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.clip));
                float opaqueDistance=LinearEyeDepth(rawDepth,_ZBufferParams)/max(.001,-TransformWorldToViewDir(ray).z);
                exit=min(exit,opaqueDistance);
                clip(exit-enter-.02);
                float stepSize=(exit-enter)/9;
                float wind=_Time.y*.55;
                float sum=0,sunEdge=0;
                [unroll] for(int k=0;k<9;++k){
                    float distance=enter+(k+.5)*stepSize;
                    float3 p=eye+ray*distance;
                    float3 q=local+distance*dir;
                    // The ellipsoid only limits work. Three-dimensional turbulent
                    // cells carve holes through its middle and fray its top and ends.
                    float3 air=p+float3(-wind+i.centre.w*1.4,0,.30*wind);
                    float bend=sin(air.x*.043+air.z*.025+i.centre.w)*2.5+sin(air.z*.082-air.x*.023)*1.3;
                    half3 noise=WindField(float3((air.x+.18*air.z)/78,(air.y+bend)/29,(air.z-.21*air.x)/62));
                    float rim=saturate((1-dot(q,q))*3.2);
                    float skirt=q.y-(noise.r-.5)*.91-bend/i.shape.y*.48;
                    float hanging=smoothstep(.08,.62,.77-abs(skirt+.12));
                    float cells=(noise.r-.53)*1.40+(noise.g-.48)*.69+(noise.b-.50)*.32;
                    float density=rim*hanging*smoothstep(-.045,.35,cells);
                    sum+=density;
                    sunEdge+=density*smoothstep(.04,.64,skirt)*(1-smoothstep(.10,.44,cells));
                }
                half alpha=(1-exp(-sum*stepSize*.028h))*.61h;
                half3 fog=lerp(half3(.018,.030,.057),half3(.365,.250,.256),_ApexRidgeDawn.y);
                half forward=pow(saturate(dot(ray,_ApexRidgeSun.xyz)),3);
                half rimLight=_ApexRidgeDawn.z*forward*sunEdge/max(.015,sum);
                fog+=half3(.53,.21,.075)*rimLight+half3(.061,.018,.009)*_ApexRidgeDawn.z*forward;
                return half4(fog,alpha);
            }
            ENDHLSL
        }
    }
}

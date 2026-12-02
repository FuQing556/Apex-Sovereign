Shader "Apex/Marina Light Shaft" {
    Properties {
        _Scattering("Light scattering per metre", Vector)=(.024,.026,.033,0)
        _Length("Lit reach in metres", Float)=12
        _Lens("Lens radius / far radius", Range(.01,.5))=.12
        [HideInInspector] _PatrolStopPlane("Patrol receiving plane", Vector)=(0,1,0,0)
        [HideInInspector] _PatrolLampGain("Patrol exposure", Float)=1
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
            #pragma shader_feature_local_fragment _ MARINA_LOW_BEAMS MARINA_PATROL
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #if defined(MARINA_PATROL)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #endif
            CBUFFER_START(UnityPerMaterial)
                float4 _Scattering;
                float4 _PatrolStopPlane;
                float _Lens,_Length,_PatrolLampGain;
            CBUFFER_END
            float _MarinaRainAmount;
            float _MarinaEconomyRain;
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
                #if defined(MARINA_PATROL)
                    // Derivatives need the whole pixel quad, including lanes whose cone is occluded.
                    float3 hit=eye+ray*opaque;
                    float3 surfaceNormal=cross(ddy(hit),ddx(hit));
                    surfaceNormal*=rsqrt(max(1e-12,dot(surfaceNormal,surfaceNormal)));
                    surfaceNormal=faceforward(surfaceNormal,ray,surfaceNormal);
                #endif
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
                #elif defined(MARINA_PATROL)
                    float3 axis=TransformObjectToWorldDir(float3(0,1,0));
                    float3 light=0;
                    float planeEye=dot(eye,_PatrolStopPlane.xyz)+_PatrolStopPlane.w;
                    float planeRay=dot(ray,_PatrolStopPlane.xyz);
                    if(opaque<=leave && planeEye+opaque*planeRay>=-.025){
                        float3 h=origin+dir*opaque;
                        float t=saturate(h.y+.5);
                        float radius=.5*lerp(_Lens,1,t);
                        float rr=dot(h.xz,h.xz)/(radius*radius);
                        if(rr<1){
                            float pool=(1-smoothstep(.12,1,rr))/(1+.70*t*t);
                            float facing=saturate(-dot(surfaceNormal,axis));
                            // The illuminated receiver keeps its existing markings,
                            // paint and aggregate. The projector keeps a narrow footprint
                            // at long range; low-angle asphalt should still catch its centre.
                            float3 base=SampleSceneColor(GetNormalizedScreenSpaceUV(i.clip));
                            light=pool*sqrt(facing)*(float3(.22,.222,.216)+min(base,.50)*1.24);
                        }
                    }
                    float end=min(leave,opaque);
                    if(abs(planeRay)>.0001){
                        float boundary=-planeEye/planeRay;
                        if(planeRay<0)end=min(end,boundary);else entry=max(entry,boundary);
                    }else if(planeEye<0)return 0;
                    // Integrate only the real conical section. Sampling the full
                    // bounding box skips the thin part near the lens, especially
                    // when the camera sees the cone almost side-on.
                    float span=max(0,end-entry);
                    float3 start=origin+dir*entry;
                    // Solve on the segment [0,1]. The coefficients then stay well scaled
                    // for both a drone overhead and a long, nearly axial line of sight.
                    float3 segment=dir*span;
                    float slope=.5*(1-_Lens),r0=.5*_Lens+slope*(start.y+.5),dr=slope*segment.y;
                    float qa=dot(segment.xz,segment.xz)-dr*dr;
                    float qb=dot(start.xz,segment.xz)-r0*dr;
                    float qc=dot(start.xz,start.xz)-r0*r0;
                    float low=0,high=1;
                    if(abs(qa)>.0000002){
                        float disc=qb*qb-qa*qc;
                        if(disc<0){if(qa>0)high=0;}
                        else{
                            float2 roots=(-qb+float2(-1,1)*sqrt(disc))/qa;
                            float first=min(roots.x,roots.y),last=max(roots.x,roots.y);
                            if(qa>0){low=max(low,first);high=min(high,last);}
                            else if(qc>0)low=max(low,last);
                            else if(qa+2*qb+qc>0)high=min(high,first);
                        }
                    }else if(abs(qb)>.0000002){
                        float root=-qc/(2*qb);
                        if(qb>0)high=min(high,root);else low=max(low,root);
                    }else if(qc>0)high=0;
                    entry+=low*span;
                    float chord=max(0,high-low)*span;
                    float tau=0;
                    int samples=_MarinaEconomyRain>.5?2:4;
                    float stepLength=chord/samples;
                    [loop] for(int j=0;j<samples;j++){
                        float3 h=origin+dir*(entry+stepLength*(j+.5));
                        float t=saturate(h.y+.5),radius=.5*lerp(_Lens,1,t);
                        float scatter=saturate(1-dot(h.xz,h.xz)/(radius*radius));
                        tau+=scatter*scatter*lerp(1.35,1,t)/(1+1.25*t*t);
                    }
                    // A long look up the cone used to add radiance linearly for every
                    // metre of mist, turning the chase view white as the beam crossed it.
                    // Bound the air contribution separately from the pool on the road.
                    float nearMist=1-smoothstep(.5,8,entry);
                    float lookingUpBeam=smoothstep(.65,.98,-dot(ray,axis));
                    float glare=max(nearMist,.82*lookingUpBeam);
                    float ceiling=lerp(lerp(.115,.16,_MarinaRainAmount),.022,glare);
                    float peak=max(.0001,max(_Scattering.r,max(_Scattering.g,_Scattering.b)));
                    float density=peak*tau*stepLength*lerp(1,3.05,_MarinaRainAmount);
                    float air=ceiling*(1-exp2(-1.442695*density/ceiling));
                    light+=_Scattering.rgb*(air/peak);
                    // The fleet fades whole lamps. A camera-distance fade here used to
                    // slice an oblique beam in mid-air even while its emitter stayed lit.
                    return half4(light*_PatrolLampGain,0);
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

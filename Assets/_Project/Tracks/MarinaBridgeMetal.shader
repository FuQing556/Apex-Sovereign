Shader "Apex/Marina Bridge Steel" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MarinaLighting.hlsl"
            struct Source {
                float3 vertex:POSITION; float3 normal:NORMAL; half4 finish:COLOR;
                float3 irradiance:TEXCOORD2; float3 incoming:TEXCOORD3;
            };
            struct Pixel {
                float4 clip:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1;
                half3 coating:COLOR; half3 incident:TEXCOORD2; half3 incoming:TEXCOORD3;
            };
            Pixel Vert(Source v){
                Pixel o;o.world=TransformObjectToWorld(v.vertex);o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);o.coating=MarinaLinear(v.finish.rgb);
                o.incident=v.irradiance;o.incoming=TransformObjectToWorldDir(v.incoming);return o;
            }
            half4 Frag(Pixel i):SV_Target {
                float3 n=normalize(i.normal),eye=GetWorldSpaceNormalizeViewDir(i.world),l=normalize(i.incoming);
                float nl=saturate(dot(n,l)),nv=saturate(dot(n,eye));
                // The sky catches the top flanges. The fixture below a beam reaches its
                // underside and driving-side cheek; the back of the web stays in shadow.
                float3 sky=lerp(float3(.030,.042,.061),float3(.116,.158,.224),saturate(n.y*.65+.36));
                float3 bounce=min(MarinaSpill(i.world.xz),float3(1.8,1.8,1.8))*.072*exp(-max(0,i.world.y-2)*.082);
                float3 direct=i.incident*(.022+.94*nl);
                float3 body=i.coating*(sky+bounce+direct+ApexHeadlight(i.world,n));
                float3 halfDir=SafeNormalize(l+eye);
                float nh=saturate(dot(n,halfDir)),lh=saturate(dot(l,halfDir));
                float coatF=.055+.945*pow(1-lh,5);
                float spec=nl*coatF*(.38*pow(nh,16)+14*pow(nh,88));
                float fres=.045+.19*pow(1-nv,4);
                float3 reflected=GlossyEnvironmentReflection(reflect(-eye,n),i.world,.34,1,GetNormalizedScreenSpaceUV(i.clip));
                return MarinaOutput(body+i.incident*spec+min(reflected,float3(2,2,2))*fres,i.world);
            }
            ENDHLSL
        }
        UsePass "Apex/Marina District/StreetShadow"
        UsePass "Apex/Marina District/CityDepth"
        UsePass "Apex/Marina District/CityDepthNormals"
    }
}

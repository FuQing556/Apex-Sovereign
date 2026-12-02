#ifndef APEX_MARINA_DEPTH_INCLUDED
#define APEX_MARINA_DEPTH_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

struct MarinaDepthOutput {
    half4 normal : SV_Target0;
#ifdef _WRITE_RENDERING_LAYERS
    uint layers : SV_Target1;
#endif
};

MarinaDepthOutput MarinaNormalOutput(float3 normalWS) {
    MarinaDepthOutput result;
    float3 n=SafeNormalize(normalWS);
#if defined(_GBUFFER_NORMALS_OCT)
    result.normal=half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
#else
    result.normal=half4(n,0);
#endif
#ifdef _WRITE_RENDERING_LAYERS
    result.layers=EncodeMeshRenderingLayer();
#endif
    return result;
}

// URP reconstructs camera motion from the visible surface in the depth
// prepass. The city and its wheel must have the same silhouette in every pass.
#if defined(MARINA_FLYER)
#include "MarinaFlyerMotion.hlsl"
#endif
struct MarinaDepthVertex {
    float4 position : POSITION;
    float3 normal : NORMAL;
#if defined(MARINA_FLYER)
    float4 wheel : TEXCOORD3;
#endif
};
struct MarinaDepthVaryings {
    float4 clip : SV_POSITION;
    float3 normalWS : TEXCOORD0;
};
MarinaDepthVaryings MarinaDepthVert(MarinaDepthVertex v) {
#if defined(MARINA_FLYER)
    MarinaFlyerPose(v.position.xyz,v.normal,v.wheel);
#endif
    MarinaDepthVaryings o;
    o.clip=TransformObjectToHClip(v.position.xyz);
    o.normalWS=TransformObjectToWorldNormal(v.normal);
    return o;
}
half4 MarinaDepthFrag(MarinaDepthVaryings i):SV_Target {return 0;}
MarinaDepthOutput MarinaNormalsFrag(MarinaDepthVaryings i){return MarinaNormalOutput(i.normalWS);}
#endif

#ifndef APEX_MARINA_RAIN_LIGHT_INCLUDED
#define APEX_MARINA_RAIN_LIGHT_INCLUDED
#include "MarinaLighting.hlsl"

// The baked sign spill colours rain between light poles. The three nearest poles
// add the bright cone below each real fixture, including above the pavement.
float4 _RainLampA, _RainLampB, _RainLampC;
float3 RainLamp(float4 lamp, float3 p) {
    float3 d = lamp.xyz - p;
    float radius = 2.1 + .92 * max(0, d.y);
    float cone = saturate(1 - dot(d.xz, d.xz) / (radius * radius));
    float power = cone * cone * smoothstep(-.4, 1.3, d.y) / (1 + .025 * dot(d, d));
    return abs(lamp.w) * power * lerp(float3(.84, 1.03, 1.35), float3(1.5, 1.08, .71), step(0, lamp.w));
}
float3 RainRadiance(float3 p) {
    float2 uv = (p.xz - _MarinaFieldUV.xy) * _MarinaFieldUV.zw;
    float3 spill = SAMPLE_TEXTURE2D_LOD(_MarinaIrradiance, sampler_MarinaIrradiance, uv, 0).rgb;
    float3 fromHeadlights = ApexHeadlight(p, normalize(_ApexHeadlampPosition.xyz - p + float3(0, .001, 0)));
    return float3(.16, .22, .33) + min(spill * 1.75, 2.5)
        + RainLamp(_RainLampA,p) + RainLamp(_RainLampB,p) + RainLamp(_RainLampC,p)
        + min(fromHeadlights * .28, 1.45);
}
half3 RainDisplay(float3 c) {
    #if defined(UNITY_COLORSPACE_GAMMA)
        return LinearToSRGB(max(0,c));
    #else
        return c;
    #endif
}
#endif

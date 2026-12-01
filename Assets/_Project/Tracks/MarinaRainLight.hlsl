#ifndef APEX_MARINA_RAIN_LIGHT_INCLUDED
#define APEX_MARINA_RAIN_LIGHT_INCLUDED
#include "MarinaLighting.hlsl"

// The baked sign spill colours rain between light poles. The three nearest poles
// add the bright cone below each real fixture, including above the pavement.
float4 _RainLampA, _RainLampB, _RainLampC;
float3 RainLamp(float4 lamp, float3 p) {
    float3 d = lamp.xyz - p;
    float radius = 2.8 + .98 * max(0, d.y);
    float cone = saturate(1 - dot(d.xz, d.xz) / (radius * radius));
    float falloff=rcp(1+.034*dot(d,d));
    // A small amount of spill from the fixture also catches drops beside and above it.
    float power=(.19+1.22*cone*cone*smoothstep(-.4,1.3,d.y))*falloff;
    return abs(lamp.w)*power*lerp(float3(.84,1.03,1.35),float3(1.5,1.08,.71),step(0,lamp.w));
}
float LowBeamScatter(float3 p){
    float3 delta=p-_ApexHeadlampPosition.xyz;
    float depth=dot(delta,_ApexHeadlampForward.xyz);
    if(_ApexHeadlampPosition.w<.5 || depth<=0 || depth>60)return 0;
    float side=dot(delta,_ApexHeadlampRight.xyz);
    float height=dot(delta,cross(_ApexHeadlampForward.xyz,_ApexHeadlampRight.xyz));
    float width=1.2+depth*.31;
    float cone=saturate(1-side*side/(width*width));
    float cutoff=1-smoothstep(-.12*depth,.045*depth+.05,height);
    return .94*cone*cone*cutoff/(1+depth*depth*.006);
}
float3 RainRadiance(float3 p) {
    float2 uv = (p.xz - _MarinaFieldUV.xy) * _MarinaFieldUV.zw;
    float3 spill = SAMPLE_TEXTURE2D_LOD(_MarinaIrradiance, sampler_MarinaIrradiance, uv, 0).rgb;
    // Night-sky fill and street reflections exist behind the car too. The
    // viewed car's narrow forward beams colour only their actual footprint.
    return float3(.26,.32,.40)+min(spill*2.15,2.6)
        + RainLamp(_RainLampA,p) + RainLamp(_RainLampB,p) + RainLamp(_RainLampC,p)
        + float3(1,.938,.812)*LowBeamScatter(p);
}
half3 RainDisplay(float3 c) {
    #if defined(UNITY_COLORSPACE_GAMMA)
        return LinearToSRGB(max(0,c));
    #else
        return c;
    #endif
}
#endif

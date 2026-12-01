#ifndef APEX_MARINA_LIGHTING
#define APEX_MARINA_LIGHTING
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "../Race/RaceHeadlight.hlsl"
TEXTURE2D(_MarinaIrradiance); SAMPLER(sampler_MarinaIrradiance);
TEXTURE2D(_MarinaLightPositions); SAMPLER(sampler_MarinaLightPositions);
float4 _MarinaFieldUV;
float _MarinaLampCount;
float _MarinaRainAmount;
float3 MarinaSpill(float2 world) {
    float2 uv=(world-_MarinaFieldUV.xy)*_MarinaFieldUV.zw;
    return SAMPLE_TEXTURE2D(_MarinaIrradiance,sampler_MarinaIrradiance,uv).rgb*2.0;
}
float3 MarinaLinear(float3 c) { return SRGBToLinear(saturate(c)); }
half4 MarinaOutput(float3 light,float3 w) {
    float distanceM=distance(w,_WorldSpaceCameraPos);
    float haze=1-exp(-distanceM*(.00067+.00094*_MarinaRainAmount));
    light=lerp(light,lerp(float3(.012,.020,.043),float3(.018,.026,.045),_MarinaRainAmount),haze);
    #if defined(UNITY_COLORSPACE_GAMMA)
        light=LinearToSRGB(max(light,0));
    #endif
    return half4(light,1);
}
float MarinaHash(float2 p) {
    float3 q=frac(p.xyx*float3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float MarinaNoise(float2 p) {
    float2 i=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(MarinaHash(i),MarinaHash(i+float2(1,0)),f.x),
                lerp(MarinaHash(i+float2(0,1)),MarinaHash(i+1),f.x),f.y);
}
float3 MarinaLampColour(float code) {
    if(code>10.5) return code<11.5?float3(.015,.84,1)*.46:float3(1,.045,.31)*.46;
    if(code<.5) return 0;
    if(code<1.5) return float3(.67,.83,1.0);
    if(code<2.5) return float3(1.0,.66,.36);
    if(code<3.5) return float3(.015,.84,1.0);
    if(code<4.5) return float3(1.0,.045,.31);
    if(code<5.5) return float3(1.0,.32,.055);
    if(code<6.5) return float3(.013,1,.48);
    if(code<7.5) return float3(.41,.075,1);
    return float3(.037,.31,1);
}
float4 MarinaEmitter(int cell, int row) {
    int n=max((int)_MarinaLampCount,1);
    cell=(cell+n)%n;
    return LOAD_TEXTURE2D(_MarinaLightPositions,int2(cell,row));
}
float3 MarinaGlint(float4 lamp,float3 position,float3 eye,float3 forward,float wet,float grain) {
    float3 delta=lamp.xyz-position;
    float len=max(length(delta),.1);
    float3 l=delta/len, h=normalize(l+eye+float3(0,.001,0));
    // A broad rough base and a streak in the direction of view from the rain film.
    float2 crossRoad=float2(forward.z,-forward.x);
    float along=dot(h.xz,forward.xz);
    float side=dot(h.xz,crossRoad);
    float spread=lerp(.105,.038,wet);
    float lobe=exp2(-(along*along/(spread*spread*1.8)+side*side/(spread*spread)))*wet;
    float rough=pow(saturate(h.y),18)*.16;
    float loss=1/(1+len*len*.0013);
    return MarinaLampColour(lamp.w)*loss*(rough+lobe*(2.0+grain*1.35));
}
#endif

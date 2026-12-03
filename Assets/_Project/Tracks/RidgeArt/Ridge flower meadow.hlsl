#ifndef APEX_RIDGE_FLOWER_MEADOW
#define APEX_RIDGE_FLOWER_MEADOW
TEXTURE2D(_FlowerMeadow); SAMPLER(sampler_FlowerMeadow);
half3 RidgeFlowerMeadow(half3 ground,float3 p,half3 n,half cover,half patch)
{
    if(cover<.008h)return ground;
    // Keep the colony on the benches between the rock ribs.
    half soil=smoothstep(.57,.83,n.y);
    float2 flat=float2(p.x*.77-p.z*.64,p.z*.77+p.x*.64);
    float2 uv=flat*.20;
    // Use a second projection on steep slopes. Its fixed axes avoid swimming
    // as neighbouring surface normals change across a single flower clump.
    half3 flowers=SAMPLE_TEXTURE2D(_FlowerMeadow,sampler_FlowerMeadow,uv).rgb;
    float3 w=pow(abs(n),4);
    half3 east=SAMPLE_TEXTURE2D(_FlowerMeadow,sampler_FlowerMeadow,p.zy*.18).rgb;
    half3 north=SAMPLE_TEXTURE2D(_FlowerMeadow,sampler_FlowerMeadow,p.xy*.18).rgb;
    flowers=(flowers*w.y+east*w.x+north*w.z)/max(.01,w.x+w.y+w.z);
    half luminance=dot(flowers,half3(.2126,.7152,.0722));
    flowers=lerp(luminance.xxx,flowers,.80h);
    half distanceBlend=smoothstep(55,135,distance(p,GetCameraPositionWS()));
    half growth=smoothstep(.08,.80,cover+(patch-.5)*.52)*soil*distanceBlend;
    return lerp(ground,flowers,growth*.55h);
}
#endif

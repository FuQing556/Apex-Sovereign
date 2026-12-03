#ifndef APEX_RIDGE_ROAD_LIGHTING_INCLUDED
#define APEX_RIDGE_ROAD_LIGHTING_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "../../Race/RaceHeadlight.hlsl"
#include "Ridge skyline.hlsl"

float RidgeRoadCorner(int2 cell)
{
    uint h=asuint(cell.x)*0x8da6b343u ^ asuint(cell.y)*0xd8163841u;
    h^=h>>16;h*=0x7feb352du;h^=h>>15;
    return (h & 0x00ffffffu)*(1.0/16777216.0);
}
float RidgeRoadNoise(float2 p)
{
    int2 cell = (int2)floor(p);
    float2 d = frac(p);
    d = d*d*(3-2*d);
    return lerp(lerp(RidgeRoadCorner(cell),RidgeRoadCorner(cell+int2(1,0)),d.x),
                lerp(RidgeRoadCorner(cell+int2(0,1)),RidgeRoadCorner(cell+int2(1,1)),d.x),d.y);
}

half3 RidgeRoadLight(float3 world, half3 normal, float4 screen, float2 horizon, Light sun)
{
    half2 visibility = RidgeSkyVisibility(horizon);
    half3 light = max(0,SampleSH(normal))*visibility.x
        + sun.color*(saturate(dot(normal,sun.direction))*sun.shadowAttenuation*visibility.y);
    light += ApexHeadlight(world,normal);
    #if defined(_ADDITIONAL_LIGHTS)
        InputData inputData=(InputData)0;
        inputData.positionWS=world;
        inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(screen);
        uint count=GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(count)
            #if USE_CLUSTER_LIGHT_LOOP
                uint index=lightIndex;
            #else
                uint index=GetPerObjectLightIndex(lightIndex);
            #endif
            #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                float4 source=_AdditionalLightsBuffer[index].position;
            #else
                float4 source=_AdditionalLightsPosition[index];
            #endif
            // The car's URP spot shares the optical centre of the dipped-beam model above.
            float3 delta=source.xyz-_ApexHeadlampPosition.xyz;
            if(_ApexHeadlampPosition.w<=0 || source.w==0 || dot(delta,delta)>.0001){
                Light lamp=GetAdditionalLight(lightIndex,world,half4(1,1,1,1));
                light+=lamp.color*(saturate(dot(normal,lamp.direction))*lamp.distanceAttenuation*lamp.shadowAttenuation);
            }
        LIGHT_LOOP_END
    #endif
    return light;
}
#endif

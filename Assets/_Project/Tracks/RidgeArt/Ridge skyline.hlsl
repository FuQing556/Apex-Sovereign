#ifndef APEX_RIDGE_SKYLINE_INCLUDED
#define APEX_RIDGE_SKYLINE_INCLUDED
float4 _ApexRidgeDawn, _ApexRidgeSun;

// UV1 comes from the actual height field. Nearby objects without a survey sample
// retain normal local URP lighting. The two factors are diffuse sky and direct sun.
half2 RidgeSkyVisibility(float2 horizon)
{
    if(horizon.y<=.001 || _ApexRidgeDawn.x<.5) return half2(1,1);
    half sun=smoothstep(horizon.x-.024,horizon.x+.024,_ApexRidgeSun.y);
    return half2(lerp(.48,1.0,horizon.y),lerp(1.0,sun,_ApexRidgeDawn.z));
}

// Forward scatter through the ENE valleys. The upper slopes catch reddened
// skylight above a sheltered valley before direct sun clears the local ridge.
half3 RidgeMountainAir(half3 lit,float3 world,half3 normal,half2 horizon)
{
    if(_ApexRidgeDawn.x<.5 || _ApexRidgeDawn.z<=0) return lit;
    float3 ray=world-GetCameraPositionWS();
    float range=max(1,length(ray));
    float3 direction=ray/range;
    float east=saturate(dot(direction,normalize(float3(_ApexRidgeSun.x,.22,_ApexRidgeSun.z))));
    float mist=smoothstep(105,1150,range)*pow(east,4);
    float openSky=smoothstep(.46,.88,horizon.y)*(1-smoothstep(.14,.59,horizon.x));
    float highEast=smoothstep(38,238,world.y)*saturate(dot(normal,normalize(float3(_ApexRidgeSun.x,.30,_ApexRidgeSun.z))));
    float ember=_ApexRidgeDawn.z,day=_ApexRidgeDawn.y;
    lit+=half3(.084,.026,.010)*highEast*openSky*ember;
    half3 air=lerp(half3(.27,.072,.036),half3(.81,.405,.221),day);
    return lerp(lit,air,mist*(.18+.10*day)*ember);
}
#endif

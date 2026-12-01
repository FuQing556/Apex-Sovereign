#ifndef APEX_MARINA_FLYER_MOTION
#define APEX_MARINA_FLYER_MOTION
float4 _MarinaFlyerTurn;
float3 _MarinaFlyerAxle;
// UV3 holds the offset from axle to vertex on the rim, or axle to suspension pin on a cabin.
// Every point on a cabin consequently receives the same translation.
void MarinaFlyerPose(inout float3 position,inout float3 direction,float4 binding){
    float3 a=_MarinaFlyerAxle;
    position+=binding.xyz*_MarinaFlyerTurn.x+cross(a,binding.xyz)*_MarinaFlyerTurn.y;
    direction+=binding.w*((direction-a*dot(direction,a))*_MarinaFlyerTurn.x+cross(a,direction)*_MarinaFlyerTurn.y);
}
#endif

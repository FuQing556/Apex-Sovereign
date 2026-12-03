#ifndef APEX_RACE_HEADLIGHT_INCLUDED
#define APEX_RACE_HEADLIGHT_INCLUDED
float4 _ApexHeadlampPosition;
float4 _ApexHeadlampForward;
float4 _ApexHeadlampRight;
float3 ApexHeadlight(float3 positionWS, float3 normalWS) {
    float3 fromLamp=positionWS-_ApexHeadlampPosition.xyz;
    float depth=dot(fromLamp,_ApexHeadlampForward.xyz);
    if (_ApexHeadlampPosition.w<=0 || depth<=0 || depth>=90) return 0;
    float side=dot(fromLamp,_ApexHeadlampRight.xyz);
    float height=dot(fromLamp,cross(_ApexHeadlampForward.xyz,_ApexHeadlampRight.xyz));
    float width=1.1+depth*.29;
    float2 offsets=(side+float2(-.73,.73))/width;
    float2 beam=exp2(-2.5*offsets*offsets);
    float cutoff=1-smoothstep(-.045,.045,(height+.019*depth)/max(depth,1));
    float facing=saturate(dot(normalWS,normalize(-fromLamp)))*.85+.15;
    return float3(1,.938,.812)*(beam.x+beam.y)*cutoff*facing*
           (9/(1+depth*depth*.0035))*(1-smoothstep(66,90,depth))*_ApexHeadlampPosition.w;
}
#endif

#ifndef APEX_MARINA_SIGNAL_PULSE_INCLUDED
#define APEX_MARINA_SIGNAL_PULSE_INCLUDED
float MarinaSignalPulse(float t,float period,float phase,float duration) {
    if(period<=0) return 1;
    float elapsed=frac((t+phase)/period)*period;
    float edge=min(.12,duration*.22);
    return smoothstep(0,edge,elapsed)*(1-smoothstep(duration-edge,duration,elapsed));
}
float MarinaBuoyPulse(float t,float3 timing) {
    return MarinaSignalPulse(t,timing.x,timing.y,timing.z);
}
#endif

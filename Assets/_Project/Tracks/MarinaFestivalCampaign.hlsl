#ifndef APEX_MARINA_FESTIVAL_CAMPAIGN
#define APEX_MARINA_FESTIVAL_CAMPAIGN

// Each half of the festival atlas is a square photographic plate. Move the
// subject in plate space so a reflection sees precisely the same frame.
float2 MarinaFestivalUV(float2 panel, float program, float aspect, float time) {
    float2 p=(panel-.5)*min(float2(aspect,1/aspect),1);
    if(program<.5) {
        float trailing=saturate(.65-p.y);
        p.x+=.014*sin(6*p.y+time*.83)*trailing + .006*sin(14*p.y-time*1.12)*trailing;
        p.y+=.013*sin(time*.74+1.1);
    } else {
        // Oscillating exhibition turntable, with a small pan around its hub.
        float s,c;
        sincos(.092*sin(time*.48),s,c);
        p=float2(c*p.x-s*p.y,s*p.x+c*p.y);
    }
    float2 crop=clamp(p*.93+.5,.007,.993);
    return float2((crop.x+program)*.5,crop.y);
}

float3 MarinaFestivalEmission(float3 pixels, float2 uv, float program, float time) {
    #if defined(UNITY_COLORSPACE_GAMMA)
        pixels=SRGBToLinear(pixels);
    #endif
    float bright=max(pixels.r,max(pixels.g,pixels.b));
    float sweep=sin(time*.77+uv.y*4.3-uv.x*(program<.5?2.7:5.1));
    return pixels*(1.10+1.52*smoothstep(.10,.78,bright))*(1+.105*sweep);
}
#endif

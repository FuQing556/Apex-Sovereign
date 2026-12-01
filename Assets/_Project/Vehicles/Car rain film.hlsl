#ifndef APEX_CAR_RAIN_FILM_INCLUDED
#define APEX_CAR_RAIN_FILM_INCLUDED

float4x4 _MarinaWetCarFrames[4];
float _MarinaEconomyRain;
float _MarinaWetCarTime;

float3 WaterSeed(float2 tile) {
    float3 h=frac(tile.xyx*float3(.1031,.11369,.13787));
    h+=dot(h,h.yxz+33.33);
    return frac((h.xxy+h.yzz)*h.zyx);
}

// A bead and its tapering wake share a fixed seed on the panel. Rotating the
// airflow bends the trail around that seed without sliding the whole pattern.
float2 WaterDrop(float2 uv,float2 down,float seconds,float motion,float density,
                 float pitch,out float rim) {
    float2 cells=uv/pitch;
    float footprint=max(length(ddx(cells)),length(ddy(cells)));
    float3 seed=WaterSeed(floor(cells));
    float phase=frac(seconds*(.32+.48*seed.y)+seed.z);
    float lengthCell=motion*(.21+.43*seed.y*seed.y);
    // Give each lane more lateral variation but keep both ends of its run
    // inside the tile. This avoids evenly spaced dots and seams at cell edges.
    float2 centre=.5+(seed.xy-.5)*(.82-abs(down)*lengthCell)+down*((phase-.5)*lengthCell);
    float2 rel=frac(cells)-centre;
    float along=dot(rel,down);
    float trail=clamp(-along,0,lengthCell*phase);
    float2 delta=rel+down*trail;
    float width=lerp(.040,.091,seed.z*seed.z)*lerp(1,.30,saturate(trail*8));
    float rad=length(delta);
    float aa=clamp(footprint*.45,.009,.17);
    float edge=1-smoothstep(width-aa,width+aa,rad);
    float coverage=edge*smoothstep(0,.1,phase)*(1-smoothstep(.78,1,phase))
        *step(seed.x,density)*(1-smoothstep(.20,.65,footprint));
    float2 slope=delta/max(width,.001)*coverage;
    rim=coverage*saturate(rad/width);
    return slope;
}

float3 CarWaterNormal(float3 p,float3 n,out float rim,out float film) {
    rim=0;film=0;
    if(_MarinaRainAmount<=0 || unity_RendererUserValue==0 || unity_RendererUserValue>4)return n;
    float rangeSq=dot(p-_WorldSpaceCameraPos,p-_WorldSpaceCameraPos);
    if(rangeSq>=324)return n;
    float4x4 frame=_MarinaWetCarFrames[unity_RendererUserValue-1];
    if(frame[3].w<=0)return n;
    float3 panelPosition=mul((float3x3)frame,p)+float3(frame[0].w,frame[1].w,frame[2].w);
    float3 localN=normalize(mul((float3x3)frame,n));
    // Dominant-plane coordinates give physical metre spacing on both FBX
    // imports, including panels with overlapping UV islands or a 100x mesh scale.
    float3 dominant=abs(localN);
    bool top=dominant.y>=max(dominant.x,dominant.z);
    float3 u=(!top && dominant.x>dominant.z)?float3(0,0,1):float3(1,0,0);
    float3 v=top?float3(0,0,1):float3(0,1,0);
    float2 uv=float2(dot(panelPosition,u),dot(panelPosition,v));
    float3 force=frame[3].xyz;
    force-=localN*dot(force,localN);
    float2 projected=float2(dot(force,u),dot(force,v));
    float strength=length(projected);
    float2 flow=projected/max(.001,strength);
    float exposure=smoothstep(-.42,.12,localN.y);
    film=exposure*(1-smoothstep(36,324,rangeSq));
    float motion=saturate(strength*.077);
    float seconds=_MarinaWetCarTime;
    float2 slope=WaterDrop(uv,flow,seconds,motion,.82,.15,rim);
    if(_MarinaEconomyRain<.5 && rangeSq<64){
        float fine;
        slope+=WaterDrop(uv+float2(3.17,1.89),flow,seconds*.71,motion*.4,.69,.051,fine)*.52;
        rim+=fine*.36;
    }
    float3 tilt=u*slope.x+v*slope.y;
    tilt-=localN*dot(tilt,localN);
    rim*=film;
    return normalize(n+mul(tilt,(float3x3)frame)*(.52*film));
}
#endif

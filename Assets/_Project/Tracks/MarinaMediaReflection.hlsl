#ifndef APEX_MARINA_MEDIA_REFLECTION_INCLUDED
#define APEX_MARINA_MEDIA_REFLECTION_INCLUDED
#include "MarinaFestivalCampaign.hlsl"
TEXTURE2D(_MarinaFestivalCampaigns);
float3 MarinaReflectedMedia(TEXTURE2D(table),TEXTURE2D_PARAM(artwork,artSampler),int cell,int row,float3 p,float3 ray,float mip){
    float4 centre=LOAD_TEXTURE2D(table,int2(cell,row));
    if(centre.w<2)return 0;
    float4 span=LOAD_TEXTURE2D(table,int2(cell,row+1));
    float3 right=float3(span.x,0,span.z),normal=float3(right.z,0,-right.x);
    float facing=-dot(ray,normal);
    if(facing<.05)return 0;
    float travel=dot(p-centre.xyz,normal)/facing;
    if(travel<=0 || travel>280)return 0;
    float3 offset=p+ray*travel-centre.xyz;
    float2 uv=float2(dot(offset,right)/centre.w,offset.y/span.w)+.5;
    float edge=max(abs(uv.x-.5),abs(uv.y-.5));
    if(edge>.61)return 0;
    float4 crop=LOAD_TEXTURE2D(table,int2(cell,row+2));
    mip+=.004*travel;
    float3 art;
    if(crop.x<-.5){
        float program=-crop.x-1;
        float2 st=MarinaFestivalUV(saturate(uv),program,centre.w/span.w,_Time.y);
        art=SAMPLE_TEXTURE2D_LOD(_MarinaFestivalCampaigns,artSampler,st,mip).rgb;
        art=MarinaFestivalEmission(art,saturate(uv),program,_Time.y);
    }else{
        art=SAMPLE_TEXTURE2D_LOD(artwork,artSampler,crop.xy+saturate(uv)*crop.zw,mip).rgb;
        #if defined(UNITY_COLORSPACE_GAMMA)
            art=SRGBToLinear(art);
        #endif
    }
    return art*span.y*(1-smoothstep(.40,.61,edge))*(1-smoothstep(160,280,travel));
}
#endif

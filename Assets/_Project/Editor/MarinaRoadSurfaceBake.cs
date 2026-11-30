using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
internal static class MarinaRoadSurfaceBake {
    const float Lap=MarinaStreets.LapMetres;
    const int Lateral=256,Longitudinal=2048;
    struct Bend {public float apex,halfLength,sign,strength;}

    static List<Bend> Bends(Vector3[] route) {
        int n=route.Length;
        float ds=Lap/n;
        int[] directions=new int[n];float[] curvature=new float[n];
        for(int i=0;i<n;i++){
            var enter=route[i]-route[(i+n-5)%n];
            var leave=route[(i+5)%n]-route[i];
            float k=Vector3.SignedAngle(enter,leave,Vector3.up)*Mathf.Deg2Rad/(5*ds);
            curvature[i]=k;directions[i]=Mathf.Abs(k)>.0037f?(k>0?1:-1):0;
        }
        int origin=System.Array.FindIndex(directions,d=>d==0);
        if(origin<0)origin=0;
        var corners=new List<Bend>();
        for(int walk=0;walk<n;){
            int idx=(walk+origin)%n,sign=directions[idx],start=walk;
            if(sign==0){walk++;continue;}
            float integral=0;
            while(walk<n && directions[(walk+origin)%n]==sign){
                integral+=Mathf.Abs(curvature[(walk+origin)%n])*ds;walk++;
            }
            float length=(walk-start)*ds;
            if(length<16 || integral<.18f)continue;
            corners.Add(new Bend{apex=Mathf.Repeat((origin+start)*ds+length*.56f,Lap),halfLength=length*.5f,
                sign=sign,strength=Mathf.Lerp(.54f,.90f,Mathf.InverseLerp(.28f,1.30f,integral))});
        }
        return corners;
    }
    static float Bell(float x,float halfWidth) {
        float t=1-Mathf.Clamp01(Mathf.Abs(x)/halfWidth);
        return t*t*(3-2*t);
    }
    static float Hash(int index,int salt) {
        uint v=unchecked((uint)(index*197491+salt*82751+41813));
        v^=v>>15;v*=0x2c1b3c6d;v^=v>>12;
        return (v&65535)/65535f;
    }
    static byte Channel(float t)=>(byte)Mathf.RoundToInt(Mathf.Clamp01(t)*255);

    internal static Texture2D Bake(Circuit course,string folder) {
        var route=course.mapCenterline;var map=new MarinaStreets();
        var corners=Bends(route);
        if(corners.Count==0)throw new System.InvalidOperationException("The Marina road survey contains no turns.");
        var pixels=new Color32[Lateral*Longitudinal];
        for(int y=0;y<Longitudinal;y++){
            float station=(y+.5f)*Lap/Longitudinal;
            float q=station*route.Length/Lap;
            int i=Mathf.FloorToInt(q),j=(i+1)%route.Length;
            var centre=Vector3.Lerp(route[i],route[j],q-i);
            var side=Vector3.Cross(Vector3.up,(route[j]-route[i]).normalized);
            float roadWidth=map.Width(centre);
            float pathOffset=0,turning=0;
            foreach(var c in corners){
                float delta=Mathf.Repeat(station-c.apex+Lap*.5f,Lap)-Lap*.5f;
                float reach=c.halfLength;
                float apex=Bell(delta,Mathf.Max(24,reach*1.15f));
                float before=Bell(delta+reach+20,Mathf.Max(43,reach*.72f));
                float after=Bell(delta-reach-16,Mathf.Max(46,reach*.76f));
                pathOffset+=c.sign*c.strength*(apex-before*.75f-after*.72f);
                turning=Mathf.Max(turning,apex);
            }
            float cross=Mathf.Clamp(pathOffset,-.87f,.87f)*(roadWidth*.5f-2);
            // Deterministic repair parcels in local road metres. Most blocks contain no patch.
            int block=Mathf.FloorToInt(station/64);
            bool repair=Hash(block,23)>.47f;
            float repairZ=block*64+Mathf.Lerp(12,48,Hash(block,37));
            float repairX=(Hash(block,71)-.5f)*(roadWidth-6);
            float repairLength=Mathf.Lerp(3,11,Hash(block,83));
            float repairWidth=Mathf.Lerp(1.1f,3.8f,Hash(block,89));
            float skew=(Hash(block,103)-.5f)*.18f;
            for(int x=0;x<Lateral;x++){
                float lateral=((x+.5f)/Lateral-.5f)*roadWidth;
                var p=centre+side*lateral;
                float slow=Mathf.PerlinNoise(p.x*.066f+151,p.z*.066f+332);
                float medium=Mathf.PerlinNoise(p.x*.30f+705,p.z*.30f+101);
                float across=lateral-cross;
                float line=Mathf.Exp(-across*across*.48f);
                // Two 0.2 m-wide contact strips sit inside a wider, feathered rubber band.
                float tyres=Mathf.Exp(-Mathf.Pow((Mathf.Abs(across)-.82f)/.27f,2));
                float rubber=(.50f+.32f*turning)*(.64f*line+.36f*tyres)*(.78f+.36f*medium);
                float z=station-repairZ;
                float edge=Mathf.Max(Mathf.Abs(lateral-repairX-z*skew)-repairWidth,Mathf.Abs(z)-repairLength);
                edge+=(medium-.5f)*.26f;
                float patch=repair?Mathf.Clamp01(.5f-edge/.30f):0;
                float joint=repair?Bell(edge,.27f):0;
                float gutter=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.49f,Mathf.Abs(lateral)/roadWidth));
                float water=Mathf.Clamp01((slow*.69f+medium*.24f-.24f)*1.85f+gutter*.21f+joint*.17f-rubber*.32f);
                pixels[y*Lateral+x]=new Color32(Channel(rubber),Channel(patch),Channel(water),Channel(joint));
            }
        }
        string path=folder+"/Marina asphalt wear and moisture.asset";
        var field=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        bool create=!field;
        if(create)field=new Texture2D(Lateral,Longitudinal,TextureFormat.RGBA32,true,true){name="Marina asphalt wear and moisture"};
        field.filterMode=FilterMode.Trilinear;field.anisoLevel=4;
        field.wrapModeU=TextureWrapMode.Clamp;field.wrapModeV=TextureWrapMode.Repeat;
        field.SetPixels32(pixels);field.Apply(true,false);
        if(create)AssetDatabase.CreateAsset(field,path);else EditorUtility.SetDirty(field);
        Debug.Log($"Marina road surfacing: {corners.Count} curvature-derived bends, {Lateral} x {Longitudinal} wear texels.");
        return field;
    }
}
}

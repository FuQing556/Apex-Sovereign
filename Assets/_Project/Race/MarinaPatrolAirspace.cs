using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Apex {
// The skyline includes many batched facades without colliders. Heights are in
// two-metre increments above the circuit origin; zero denotes open air.
public sealed class MarinaPatrolAirspace : ScriptableObject {
    public const float Cell=4f;
    public int minX,minZ,columns;
    public byte[] skyline;
    // Static optical surfaces are separate from the heights used to clear roofs in flight.
    // Packed blittable records keep the city asset compact and require no runtime tree build.
    [HideInInspector] public byte[] opticalNodes;
    [HideInInspector] public byte[] opticalFaces;
    [StructLayout(LayoutKind.Sequential)]
    public struct OpticalNode {
        public Vector3 min,max;
        public int after,first,count;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct OpticalFace {
        public Vector3 a,ab,ac;
    }

    public float Roof(int x,int z) {
        int i=x-minX,j=z-minZ;
        if (skyline==null || (uint)i>=(uint)columns || j<0 || j>=skyline.Length/columns) return 0;
        return 2f*skyline[j*columns+i];
    }

    public bool ClearSight(Vector3 from,Vector3 to)=>!TryObstruction(from,to,out _);

    public bool TryObstruction(Vector3 from,Vector3 to,out Vector3 point)
        =>TryObstruction(from,to,out point,out _);

    public bool TryObstruction(Vector3 from,Vector3 to,out Vector3 point,out Vector3 normal) {
        point=to;normal=Vector3.up;
        if(opticalNodes is {Length:>0} && opticalFaces is {Length:>0})
            return SurfaceHit(from,to,ref point,ref normal);
        if (columns<=0 || skyline==null) return false;
        var delta=to-from;
        int x=Mathf.FloorToInt(from.x/Cell),z=Mathf.FloorToInt(from.z/Cell);
        int stepX=delta.x>0?1:-1, stepZ=delta.z>0?1:-1;
        float spanX=Mathf.Abs(delta.x)>.0001f?Cell/Mathf.Abs(delta.x):float.PositiveInfinity;
        float spanZ=Mathf.Abs(delta.z)>.0001f?Cell/Mathf.Abs(delta.z):float.PositiveInfinity;
        float edgeX=float.IsInfinity(spanX)?spanX:((x+(stepX>0?1:0))*Cell-from.x)/delta.x;
        float edgeZ=float.IsInfinity(spanZ)?spanZ:((z+(stepZ>0?1:0))*Cell-from.z)/delta.z;
        float enter=0;var entryNormal=Vector3.up;
        while(enter<=1){
            float exit=Mathf.Min(1,Mathf.Min(edgeX,edgeZ));
            float roof=Roof(x,z);
            if(roof>0 && Mathf.Min(from.y+enter*delta.y,from.y+exit*delta.y)<=roof){
                float hit=delta.y<-.0001f?Mathf.Max(enter,(roof-from.y)/delta.y):enter;
                point=from+delta*Mathf.Min(exit,hit);
                normal=hit>enter?Vector3.up:entryNormal;
                return true;
            }
            if(exit>=1)break;
            bool crossX=edgeX<=edgeZ,crossZ=edgeZ<=edgeX;
            entryNormal=crossX?new Vector3(-stepX,0,0):new Vector3(0,0,-stepZ);
            if(crossX){x+=stepX;edgeX+=spanX;}
            if(crossZ){z+=stepZ;edgeZ+=spanZ;}
            enter=exit;
        }
        return false;
    }

    bool SurfaceHit(Vector3 from,Vector3 to,ref Vector3 point,ref Vector3 normal) {
        var nodes=MemoryMarshal.Cast<byte,OpticalNode>(opticalNodes.AsSpan());
        var faces=MemoryMarshal.Cast<byte,OpticalFace>(opticalFaces.AsSpan());
        var delta=to-from;
        var inv=new Vector3(1/delta.x,1/delta.y,1/delta.z);
        int nearest=-1;
        float best=1;
        for(int i=0;i<nodes.Length;){
            ref var n=ref nodes[i];
            float start=0,end=best;
            if(!Within(from.x,inv.x,n.min.x,n.max.x,ref start,ref end) ||
               !Within(from.y,inv.y,n.min.y,n.max.y,ref start,ref end) ||
               !Within(from.z,inv.z,n.min.z,n.max.z,ref start,ref end)){
                i=n.after;continue;
            }
            i++;
            for(int k=n.first;k<n.first+n.count;k++){
                ref var f=ref faces[k];
                var h=Vector3.Cross(delta,f.ac);
                float det=Vector3.Dot(f.ab,h);
                if(Mathf.Abs(det)<1e-7f)continue;
                var s=from-f.a;
                float u=Vector3.Dot(s,h)/det;
                if(u<0 || u>1)continue;
                var q=Vector3.Cross(s,f.ab);
                float v=Vector3.Dot(delta,q)/det;
                if(v<0 || u+v>1)continue;
                float t=Vector3.Dot(f.ac,q)/det;
                if(t<0 || t>=best)continue;
                best=t;nearest=k;
            }
        }
        if(nearest<0)return false;
        point=from+delta*best;
        ref var hit=ref faces[nearest];
        normal=Vector3.Cross(hit.ab,hit.ac).normalized;
        if(Vector3.Dot(normal,delta)>0)normal=-normal;
        return true;
    }

    static bool Within(float origin,float inv,float min,float max,ref float start,ref float end) {
        if(float.IsInfinity(inv))return origin>=min && origin<=max;
        float a=(min-origin)*inv,b=(max-origin)*inv;
        start=Mathf.Max(start,Mathf.Min(a,b));end=Mathf.Min(end,Mathf.Max(a,b));
        return start<=end;
    }
}
}

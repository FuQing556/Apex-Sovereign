using UnityEngine;

namespace Apex {
// The skyline includes many batched facades without colliders. Heights are in
// two-metre increments above the circuit origin; zero denotes open air.
public sealed class MarinaPatrolAirspace : ScriptableObject {
    public const float Cell=4f;
    public int minX,minZ,columns;
    public byte[] skyline;

    public float Roof(int x,int z) {
        int i=x-minX,j=z-minZ;
        if (skyline==null || (uint)i>=(uint)columns || j<0 || j>=skyline.Length/columns) return 0;
        return 2f*skyline[j*columns+i];
    }

    public bool ClearSight(Vector3 from,Vector3 to)=>!TryObstruction(from,to,out _);

    public bool TryObstruction(Vector3 from,Vector3 to,out Vector3 point) {
        point=to;
        if (columns<=0 || skyline==null) return false;
        var delta=to-from;
        int x=Mathf.FloorToInt(from.x/Cell),z=Mathf.FloorToInt(from.z/Cell);
        int stepX=delta.x>0?1:-1, stepZ=delta.z>0?1:-1;
        float spanX=Mathf.Abs(delta.x)>.0001f?Cell/Mathf.Abs(delta.x):float.PositiveInfinity;
        float spanZ=Mathf.Abs(delta.z)>.0001f?Cell/Mathf.Abs(delta.z):float.PositiveInfinity;
        float edgeX=float.IsInfinity(spanX)?spanX:((x+(stepX>0?1:0))*Cell-from.x)/delta.x;
        float edgeZ=float.IsInfinity(spanZ)?spanZ:((z+(stepZ>0?1:0))*Cell-from.z)/delta.z;
        float enter=0;
        while(enter<=1){
            float exit=Mathf.Min(1,Mathf.Min(edgeX,edgeZ));
            float roof=Roof(x,z);
            if(roof>0 && Mathf.Min(from.y+enter*delta.y,from.y+exit*delta.y)<=roof){
                float hit=delta.y<-.0001f?Mathf.Max(enter,(roof-from.y)/delta.y):enter;
                point=from+delta*Mathf.Min(exit,hit);return true;
            }
            if(exit>=1)break;
            bool crossX=edgeX<=edgeZ,crossZ=edgeZ<=edgeX;
            if(crossX){x+=stepX;edgeX+=spanX;}
            if(crossZ){z+=stepZ;edgeZ+=spanZ;}
            enter=exit;
        }
        return false;
    }
}
}

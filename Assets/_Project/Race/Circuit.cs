using UnityEngine;
namespace Apex {
public class Circuit : MonoBehaviour {
    public Transform grid;
    [Tooltip("交错发车格的单侧横距和相邻车号的纵距（米），纵距为零时采用并排发车。")]
    public Vector2 startingBoxSpacing;
    public bool HasStartingBoxes=>startingBoxSpacing.y>0;
    public const float GridNoseClearance=.25f;
    public Vector3 StartingBoxFront(int slot){
        var start=gates[0];
        var x=(slot%2==0?-1:1)*startingBoxSpacing.x;
        return start.position+start.right*x-start.forward*((slot+1)*startingBoxSpacing.y);
    }
    public Pose RaceStart(int slot,int count,float abreastSpacing,RaceCar prefab){
        if(!HasStartingBoxes)
            return new Pose(grid.position+grid.right*((slot-(count-1)*.5f)*abreastSpacing),grid.rotation);
        var start=gates[0];
        var height=Vector3.Dot(grid.position-start.position,start.up);
        var position=StartingBoxFront(slot)+start.up*height-start.forward*(NoseReach(prefab)+GridNoseClearance);
        return new Pose(position,start.rotation);
    }
    // Project the authored meshes, including the splitter, onto the car's local forward axis.
    // Runs once per entrant at spawn. Chassis collision boxes omit some of the bodywork.
    public static float NoseReach(RaceCar prefab){
        var toCar=prefab.transform.worldToLocalMatrix;
        float reach=0;
        foreach(var part in prefab.GetComponentsInChildren<MeshFilter>()){
            if(!part.sharedMesh)continue;
            var t=toCar*part.transform.localToWorldMatrix;
            var b=part.sharedMesh.bounds;var e=b.extents;
            float radius=Mathf.Abs(t.m20)*e.x+Mathf.Abs(t.m21)*e.y+Mathf.Abs(t.m22)*e.z;
            reach=Mathf.Max(reach,t.MultiplyPoint3x4(b.center).z+radius);
        }
        return reach;
    }
    public Vector3[] mapCenterline;
    public MeshFilter padMarkings;
    public BoxCollider padBoundary;
    public Transform[] gates;
    [Tooltip("各计数门局部 X 轴上左右护栏内侧的位置，由赛道构建工具烘焙。")]
    public Vector2[] gateLateralLimits;
    public int laps=1;
    public float gateHalfWidth=7, gateHalfHeight=3, startDelay=3, resetHeight=-4;
    public bool Crossed(int gate,Vector3 a,Vector3 b){
        var t=gates[gate];a=t.InverseTransformPoint(a);b=t.InverseTransformPoint(b);
        if(a.z>=0 || b.z<0)return false;
        var hit=Vector3.Lerp(a,b,-a.z/(b.z-a.z));
        var limits=gateLateralLimits!=null && gateLateralLimits.Length==gates.Length ?
            gateLateralLimits[gate] : new Vector2(-gateHalfWidth,gateHalfWidth);
        return hit.x>=limits.x && hit.x<=limits.y && Mathf.Abs(hit.y)<=gateHalfHeight;
    }
}
}

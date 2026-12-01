using UnityEngine;

namespace Apex {
// Two commercial vessels share opposite phases of the offshore traffic circuit.
// The moored freighter lies to its anchor and has no forward wake.
public sealed class MarinaHarbourVessel : MonoBehaviour {
    public Vector3 centre;
    public Vector2 routeRadii;
    public float initialPhase,anchorHeading,length;
    public bool anchored;
    public int lane;
    public const float Period=640f;
    static readonly int[] Wake={Shader.PropertyToID("_MarinaLinerWake"),Shader.PropertyToID("_MarinaCargoWake")};
    public void PositionAt(float seconds,out Vector3 position,out Vector3 heading){
        float phase=initialPhase+Mathf.Repeat(seconds,Period)*(2*Mathf.PI/Period);
        float s=Mathf.Sin(phase),c=Mathf.Cos(phase);
        if(anchored){
            // Small changes in the swing of a 190 m hull are visible at the bow.
            var swing=Quaternion.Euler(0,anchorHeading+.76f*Mathf.Sin(seconds*.036f+initialPhase),0);
            heading=swing*Vector3.forward;
            var rest=Quaternion.Euler(0,anchorHeading,0)*Vector3.forward;
            position=centre+(rest-heading)*(length*.42f);
        }else{
            position=centre+new Vector3(routeRadii.x*c,0,routeRadii.y*s);
            heading=new Vector3(-routeRadii.x*s,0,routeRadii.y*c).normalized;
        }
    }
    public void Pose(float seconds){
        PositionAt(seconds,out var position,out var heading);
        float swell=seconds*.47f+initialPhase;
        position.y+=.17f*Mathf.Sin(swell);
        var trim=Quaternion.Euler(.19f*Mathf.Sin(swell-.71f),0,.45f*Mathf.Sin(swell*.76f+.64f));
        transform.SetPositionAndRotation(position,Quaternion.LookRotation(heading)*trim);
        if(anchored)return;
        var stern=position-heading*(length*.48f);
        Shader.SetGlobalVector(Wake[lane],new Vector4(stern.x,stern.z,heading.x,heading.z));
    }
    void Update()=>Pose(Time.timeSinceLevelLoad);
    void OnDisable(){if(!anchored)Shader.SetGlobalVector(Wake[lane],Vector4.zero);}
}
}

using UnityEngine;

namespace Apex {
// The rim and all 28 level cabins stay in two shared draws, including their tubing.
public sealed class MarinaObservationWheel : MonoBehaviour {
    public Vector3 axle;
    // One cabin pitch in a four-second view from the waterfront straight.
    public const float Period=28f*4f;
    static readonly int Turn=Shader.PropertyToID("_MarinaFlyerTurn");
    static readonly int Axis=Shader.PropertyToID("_MarinaFlyerAxle");
    public void Pose(float elapsed){
        float angle=Mathf.Repeat(elapsed,Period)*(2f*Mathf.PI/Period);
        Shader.SetGlobalVector(Axis,axle);
        Shader.SetGlobalVector(Turn,new Vector4(Mathf.Cos(angle)-1,Mathf.Sin(angle),0,0));
    }
    void OnEnable()=>Pose(Time.timeSinceLevelLoad);
    void Update()=>Pose(Time.timeSinceLevelLoad);
    void OnDisable()=>Shader.SetGlobalVector(Turn,Vector4.zero);
}
}

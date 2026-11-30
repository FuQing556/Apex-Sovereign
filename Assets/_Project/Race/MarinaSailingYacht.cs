using UnityEngine;

namespace Apex {
// Two spectator craft work the open reaches during the race. Positional wake
// uniforms let the water shader disturb the surface directly under each hull.
public sealed class MarinaSailingYacht : MonoBehaviour {
    public Vector3 loopCentre,along,across;
    public float period,initialPhase;
    public int channel;
    static readonly int[] Wake={
        Shader.PropertyToID("_MarinaYachtWakeA"),Shader.PropertyToID("_MarinaYachtWakeB")
    };
    static readonly int Surface=Shader.PropertyToID("_Surface");
    void OnEnable(){
        // Unlike city masonry the moving hull has no baked soffit occlusion
        // or emissive infill UVs. Both boats keep the shared harbour material.
        var renderer=GetComponent<MeshRenderer>();
        var values=new MaterialPropertyBlock();
        renderer.GetPropertyBlock(values);values.SetFloat(Surface,-1);renderer.SetPropertyBlock(values);
    }
    public void Pose(float elapsed){
        float phase=initialPhase+elapsed*Mathf.PI*2/period;
        float c=Mathf.Cos(phase),s=Mathf.Sin(phase);
        var position=loopCentre+along*c+across*s;
        position.y+=.075f*Mathf.Sin(elapsed*1.23f+initialPhase);
        var course=(-along*s+across*c).normalized;
        var heading=Quaternion.LookRotation(course,Vector3.up);
        transform.SetPositionAndRotation(position,heading*Quaternion.Euler(.65f*Mathf.Sin(elapsed*.86f),0,1.9f*Mathf.Sin(elapsed*.71f+phase)));
        Shader.SetGlobalVector(Wake[channel],new Vector4(position.x,position.z,course.x,course.z));
    }
    void Update()=>Pose(Time.timeSinceLevelLoad);
    void OnDisable()=>Shader.SetGlobalVector(Wake[channel],Vector4.zero);
}
}

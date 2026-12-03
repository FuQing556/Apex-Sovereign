using UnityEngine;
using UnityEngine.Rendering;

namespace Apex {
// One budgeted light follows the viewed car. Custom street materials use the same lamp pose.
public sealed class RaceHeadlights : MonoBehaviour {
    static readonly int Position=Shader.PropertyToID("_ApexHeadlampPosition");
    static readonly int Forward=Shader.PropertyToID("_ApexHeadlampForward");
    static readonly int Right=Shader.PropertyToID("_ApexHeadlampRight");
    Light beam;
    MeshRenderer rainMist;

    void CreateRainMist() {
        var material=Resources.Load<Material>("MarinaDippedBeamMist");
        if(!material)return;
        var volume=new GameObject("Rain in the dipped beams");
        volume.transform.SetParent(beam.transform,false);
        float length=material.GetFloat("_Length");
        var direction=Quaternion.Euler(86.6f,0,0);
        volume.transform.localRotation=direction;
        volume.transform.localPosition=direction*Vector3.up*(length*.5f);
        volume.transform.localScale=new Vector3(11.6f,length,2.6f);
        volume.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        rainMist=volume.AddComponent<MeshRenderer>();
        rainMist.sharedMaterial=material;
        rainMist.shadowCastingMode=ShadowCastingMode.Off;rainMist.receiveShadows=false;
        rainMist.lightProbeUsage=LightProbeUsage.Off;rainMist.reflectionProbeUsage=ReflectionProbeUsage.Off;
        rainMist.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
    }

    public void Aim(RaceCar car,float strength=1) {
        if(!beam) {
            var lens=new GameObject("Viewed car low beams");
            lens.transform.SetParent(transform,false);
            beam=lens.AddComponent<Light>();
            beam.type=LightType.Spot;
            beam.range=70; beam.spotAngle=54; beam.innerSpotAngle=27;
            beam.color=new Color(1f,.965f,.90f); beam.intensity=72;
            beam.shadows=LightShadows.None;
        }
        beam.intensity=72*strength;
        if(!rainMist && MarinaWeather.IsRaining)CreateRainMist();
        if(rainMist && rainMist.enabled!=MarinaWeather.IsRaining)rainMist.enabled=MarinaWeather.IsRaining;
        var t=car.transform;
        // The origin on the road mesh is at wheel level, the lamp centre is behind the nose.
        var position=t.TransformPoint(new Vector3(0,car.spec.frontWheelDrive?.66f:.57f,car.spec.frontWheelDrive?2.18f:1.99f));
        beam.transform.SetPositionAndRotation(position,t.rotation*Quaternion.Euler(5,0,0));
        Shader.SetGlobalVector(Position,new Vector4(position.x,position.y,position.z,strength));
        Shader.SetGlobalVector(Forward,t.forward);Shader.SetGlobalVector(Right,t.right);
    }
    void OnDisable(){
        if(rainMist)rainMist.enabled=false;
        Shader.SetGlobalVector(Position,Vector4.zero);
    }
}
}

using UnityEngine;

namespace Apex {
// One budgeted light follows the viewed car. Custom street materials use the same lamp pose.
public sealed class RaceHeadlights : MonoBehaviour {
    static readonly int Position=Shader.PropertyToID("_ApexHeadlampPosition");
    static readonly int Forward=Shader.PropertyToID("_ApexHeadlampForward");
    static readonly int Right=Shader.PropertyToID("_ApexHeadlampRight");
    Light beam;

    public void Aim(RaceCar car) {
        if(!beam) {
            var lens=new GameObject("Viewed car low beams");
            lens.transform.SetParent(transform,false);
            beam=lens.AddComponent<Light>();
            beam.type=LightType.Spot;
            beam.range=70; beam.spotAngle=54; beam.innerSpotAngle=27;
            beam.color=new Color(1f,.965f,.90f); beam.intensity=72;
            beam.shadows=LightShadows.None;
        }
        var t=car.transform;
        // The origin on the road mesh is at wheel level, the lamp centre is behind the nose.
        var position=t.TransformPoint(new Vector3(0,car.spec.frontWheelDrive?.66f:.57f,car.spec.frontWheelDrive?2.18f:1.99f));
        beam.transform.SetPositionAndRotation(position,t.rotation*Quaternion.Euler(5,0,0));
        Shader.SetGlobalVector(Position,new Vector4(position.x,position.y,position.z,1));
        Shader.SetGlobalVector(Forward,t.forward);Shader.SetGlobalVector(Right,t.right);
    }
    void OnDisable(){Shader.SetGlobalVector(Position,Vector4.zero);}
}
}

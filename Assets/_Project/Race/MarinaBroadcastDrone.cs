using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Apex {
public sealed class MarinaBroadcastDrone : MonoBehaviour {
    public MarinaPatrolRoute route;
    [Min(1)] public float cruiseKph=256;
    [Range(0,1)] public float routeOffset01;
    // Previous scene versions serialized the hover parameters and initial anchor.
    [HideInInspector] public Vector3 sweep;
    [HideInInspector] public float across=7,period=40,phase;

    static readonly int StopPlane=Shader.PropertyToID("_PatrolStopPlane");
    static readonly int LampGain=Shader.PropertyToID("_PatrolLampGain");
    readonly RaycastHit[] hits=new RaycastHit[12];
    MaterialPropertyBlock beamProperties;
    Circuit course;
    MarinaPatrolFleet fleet;
    MarinaPatrolRoute path;
    MeshRenderer body,shaftRenderer,signalRenderer;
    Transform shaft;
    Vector3 heading,axis,receiverPoint,receiverNormal;
    float distance,speed,nextPose,nextSurvey,bank,litSince;
    bool nearEye,joined;

    public RaceCar TrackedCar {get;private set;}
    public bool BeamVisible=>shaftRenderer && shaftRenderer.enabled;
    public float FlightSpeedKph=>speed*3.6f;
    public Vector3 BeamTarget {get;private set;}

    void Start(){
        course=GetComponentInParent<Circuit>();
        if(!course || course.mapCenterline==null || course.mapCenterline.Length<3){enabled=false;return;}
        fleet=course.GetComponent<MarinaPatrolFleet>();
        if(!fleet)fleet=course.gameObject.AddComponent<MarinaPatrolFleet>();
        joined=fleet.Join(this,course);
        if(!joined){Debug.LogError("Missing Marina patrol optics.",this);enabled=false;return;}
        path=route && route.LengthMetres>1?route:fleet.LegacyRoute();
        float progress=route==path?routeOffset01:path.NearestProgress(course.transform.InverseTransformPoint(transform.position));
        distance=Mathf.Repeat(progress,1)*path.LengthMetres;
        speed=Mathf.Max(1,cruiseKph/3.6f);
        body=GetComponent<MeshRenderer>();
        beamProperties=new MaterialPropertyBlock();fleet.Equip(this);
        nearEye=true;Fly(Time.time,0,transform.position);
    }

    internal void InstallOptics(Mesh mesh,Material signal,Material beam) {
        signalRenderer=Part("Navigation lights and propellers",mesh,signal);
        shaftRenderer=Part("Gimballed inspection light",Resources.GetBuiltinResource<Mesh>("Cube.fbx"),beam);
        shaft=shaftRenderer.transform;shaftRenderer.enabled=false;
    }

    MeshRenderer Part(string label,Mesh mesh,Material material){
        var part=new GameObject(label);
        part.transform.SetParent(transform,false);
        part.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;
        renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        return renderer;
    }

    internal static Mesh MakeSignals(){
        var points=new List<Vector3>();var uv=new List<Vector2>();
        var optics=new List<Vector2>();var colours=new List<Color32>();var index=new List<int>();
        void Quad(Vector3 centre,Color32 colour,float radius,float timing){
            int first=points.Count;
            for(int i=0;i<4;i++){
                points.Add(centre);uv.Add(new Vector2(i==1 || i==2?1:-1,i<2?-1:1));
                optics.Add(new Vector2(radius,timing));colours.Add(colour);
            }
            index.Add(first);index.Add(first+1);index.Add(first+2);
            index.Add(first);index.Add(first+2);index.Add(first+3);
        }
        foreach(int side in new[]{-1,1})foreach(int end in new[]{-1,1}){
            var motor=new Vector3(side*.88f,0,end*.68f);
            Quad(motor+Vector3.up*.215f,new Color32(129,166,186,255),-.51f,side*end);
            Quad(motor+Vector3.down*.054f,side>0?new Color32(30,191,255,255):new Color32(255,47,144,255),.53f,side+end*.23f);
        }
        Quad(new Vector3(0,-.39f,.16f),new Color32(238,246,255,255),.51f,0);
        var mesh=new Mesh{name="Patrol light lenses and rotor swept discs"};
        mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetUVs(1,optics);mesh.SetColors(colours);
        mesh.SetTriangles(index,0);mesh.bounds=new Bounds(Vector3.zero,new Vector3(6,5,6));
        mesh.UploadMeshData(true);return mesh;
    }

    internal void Fly(float now,float dt,Vector3 eye){
        if(!path)return;
        float desired=Mathf.Max(1,cruiseKph/3.6f);
        if(TrackedCar && TrackedCar.Chassis)
            desired=Mathf.Max(desired,TrackedCar.VisualVelocity.magnitude+14);
        speed=Mathf.MoveTowards(speed,desired,dt*26);
        distance=Mathf.Repeat(distance+speed*dt,path.LengthMetres);

        if(!nearEye && now<nextPose && (eye-transform.position).sqrMagnitude>385*385)return;
        path.Sample(distance,out var p,out var direction);
        var position=course.transform.TransformPoint(p);
        var tangent=course.transform.TransformDirection(direction).normalized;
        if(tangent.sqrMagnitude<.001f)tangent=Vector3.forward;
        if(heading.sqrMagnitude>.01f && dt>.0001f){
            float yaw=Vector3.SignedAngle(Vector3.ProjectOnPlane(heading,Vector3.up),Vector3.ProjectOnPlane(tangent,Vector3.up),Vector3.up);
            bank=Mathf.Lerp(bank,Mathf.Clamp(-yaw/Mathf.Max(dt,.016f)*.26f,-26,26),1-Mathf.Exp(-dt*8));
        }
        heading=tangent;
        float sq=(eye-position).sqrMagnitude;
        nearEye=sq<395*395;nextPose=now+.18f;
        transform.SetPositionAndRotation(position,Quaternion.LookRotation(tangent)*Quaternion.AngleAxis(bank,Vector3.forward));
        if(signalRenderer)signalRenderer.enabled=nearEye;
        if(body)body.enabled=nearEye;
    }

    Vector3 Lens=>transform.TransformPoint(new Vector3(0,-.39f,.16f));

    internal bool HasSight(Vector3 goal){
        var from=Lens;
        if(path.airspace && !path.airspace.ClearSight(course.transform.InverseTransformPoint(from),
            course.transform.InverseTransformPoint(goal)))return false;
        var delta=goal-from;float range=delta.magnitude;
        return !StaticHit(from,delta/range,Mathf.Max(.01f,range-1.4f),out _);
    }

    bool StaticHit(Vector3 from,Vector3 dir,float range,out RaycastHit nearest){
        nearest=default;
        int count=gameObject.scene.GetPhysicsScene().Raycast(from,dir,hits,range,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        bool found=false;float best=float.MaxValue;
        for(int i=0;i<count;i++){
            var h=hits[i];
            if(h.rigidbody || h.distance>=best || h.collider.gameObject.scene!=gameObject.scene)continue;
            found=true;best=h.distance;nearest=h;
        }
        return found;
    }

    internal void SetTarget(RaceCar next){
        if(TrackedCar!=next){TrackedCar=next;nextSurvey=0;}
    }

    internal void Illuminate(bool visible,float now,float dt){
        if(!shaft)return;
        if(!visible){
            if(shaftRenderer.enabled)shaftRenderer.enabled=false;
            axis=Vector3.zero;return;
        }
        bool first=!shaftRenderer.enabled;
        shaftRenderer.enabled=true;
        if(first)litSince=now;
        var lens=Lens;
        Vector3 target;
        if(TrackedCar){
            // Use the presented transform for both local physics and network cars.
            target=TrackedCar.transform.position+TrackedCar.transform.up*.68f;
        }else{
            var forward=Vector3.ProjectOnPlane(heading,Vector3.up).normalized;
            target=lens+forward*(15+7*Mathf.Sin(now*.49f+phase))+
                Vector3.Cross(Vector3.up,forward)*10*Mathf.Sin(now*.74f+phase);
            target.y=course.grid?course.grid.position.y-.35f:course.transform.position.y;
        }
        var delta=target-lens;float range=Mathf.Max(2,delta.magnitude);
        var direction=delta/range;
        axis=first?direction:Vector3.RotateTowards(axis,direction,dt*6.6f,0);
        if(axis.y>=-.015f)axis=(axis+Vector3.down*.04f).normalized;
        // Keep the pool behind a vehicle on the visible road rather than stopping
        // the cone in the roof. A car's shell receives the light at its own depth.
        float length=Mathf.Min(205,Mathf.Max(range+4,(lens.y-target.y+1.3f)/-axis.y));
        var end=lens+axis*length;
        if(first || now>=nextSurvey){
            nextSurvey=now+.064f;
            receiverPoint=end;receiverNormal=-axis;
            if(StaticHit(lens,axis,length,out var h)){receiverPoint=h.point;receiverNormal=h.normal;}
            if(path.airspace && path.airspace.TryObstruction(course.transform.InverseTransformPoint(lens),
                course.transform.InverseTransformPoint(receiverPoint),out var block)){
                receiverPoint=course.transform.TransformPoint(block);receiverNormal=-axis;
            }
        }
        BeamTarget=receiverPoint;
        // Lens zoom caps the cone's footprint and its screen overdraw during long tracking passes.
        float width=Mathf.Clamp(length*.305f,4.8f,9.2f);
        shaft.SetPositionAndRotation(lens+axis*(length*.5f),Quaternion.FromToRotation(Vector3.up,axis));
        shaft.localScale=new Vector3(width,length,width);
        beamProperties.SetVector(StopPlane,new Vector4(receiverNormal.x,receiverNormal.y,receiverNormal.z,
            -Vector3.Dot(receiverNormal,receiverPoint)+.10f));
        beamProperties.SetFloat(LampGain,Mathf.SmoothStep(0,1,(now-litSince)/.12f));
        shaftRenderer.SetPropertyBlock(beamProperties);
    }

    void OnEnable(){if(fleet && path && !joined){joined=fleet.Join(this,course);nextPose=0;nearEye=true;}}
    void OnDisable(){
        if(joined && fleet)fleet.Leave(this);
        joined=false;TrackedCar=null;
        if(shaftRenderer)shaftRenderer.enabled=false;
        if(signalRenderer)signalRenderer.enabled=false;
        if(body)body.enabled=false;
    }

}
}

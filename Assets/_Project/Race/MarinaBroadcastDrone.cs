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
    Vector3 heading,axis,aimPoint;
    float distance,speed,nextPose,bank,lampLevel,nextInspection;
    bool nearEye,joined;

    public RaceCar TrackedCar {get;private set;}
    public bool BeamVisible=>shaftRenderer && shaftRenderer.enabled;
    public float FlightSpeedKph=>speed*3.6f;
    public Vector3 BeamTarget {get;private set;}
    internal Vector3 SearchPoint {get;private set;}
    internal float TargetSince {get;private set;}
    internal float LastClearSight {get;set;}
    internal float LitSince {get;private set;}

    void Start(){
        course=GetComponentInParent<Circuit>();
        if(!course){enabled=false;return;}
        path=route;
        if(!path || path.LengthMetres<=1){
            Debug.LogWarning($"No patrol route assigned to {name}.",this);
            enabled=false;return;
        }
        fleet=course.GetComponent<MarinaPatrolFleet>();
        if(!fleet)fleet=course.gameObject.AddComponent<MarinaPatrolFleet>();
        joined=fleet.Join(this,course);
        if(!joined){Debug.LogError("Missing Marina patrol optics.",this);enabled=false;return;}
        distance=Mathf.Repeat(routeOffset01,1)*path.LengthMetres;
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
        speed=Mathf.Max(1,cruiseKph/3.6f);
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

    // The gimbal can reach a shallow angle while tracking a car. Use the same
    // lower pitch limit for acquiring a target and for moving the physical beam.
    static float TrackingSlope(float heightAboveCar)=>Mathf.Max(.055f,heightAboveCar/305);
    internal bool CanTrack(Vector3 roof){
        var delta=roof-Lens;
        float drop=-delta.y;
        return drop>3 && drop>=TrackingSlope(drop)*new Vector2(delta.x,delta.z).magnitude+.01f;
    }

    internal bool CanInspect(RaceCar car,Vector3 roof,bool held,float now){
        // The turret can glance at a car crossing the current flight corridor.
        // Once past it, continue over the district with the lens facing forward.
        if(!held && (now<nextInspection || (TrackedCar && TrackedCar!=car)))return false;
        var offset=roof-Lens;
        if(offset.y < -155f || !CanTrack(roof))return false;
        offset.y=0;
        var forward=Vector3.ProjectOnPlane(heading,Vector3.up).normalized;
        float along=Vector3.Dot(offset,forward);
        float across=Vector3.Dot(offset,Vector3.Cross(Vector3.up,forward));
        return along>=(held?-52f:-8f) && along<=(held?105f:88f) && Mathf.Abs(across)<=(held?68f:52f);
    }

    internal void UpdateSearch(float now){
        var forward=Vector3.ProjectOnPlane(heading,Vector3.up).normalized;
        var point=Lens+forward*(26+7*Mathf.Sin(now*.49f+phase));
        var side=Vector3.Cross(Vector3.up,forward);
        point+=side*(17*Mathf.Sin(now*.74f+routeOffset01*Mathf.PI*2));
        point.y=course.transform.position.y;
        SearchPoint=point;
    }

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

    internal void SetTarget(RaceCar next,float now){
        if(TrackedCar==next)return;
        TrackedCar=next;
        if(next)nextInspection=now+9f;
        TargetSince=LastClearSight=now;
    }

    internal void Extinguish(){
        lampLevel=0;
        if(shaftRenderer)shaftRenderer.enabled=false;
        if(signalRenderer){
            beamProperties.SetFloat(LampGain,0);
            signalRenderer.SetPropertyBlock(beamProperties);
        }
    }

    internal void Illuminate(bool visible,float now,float dt){
        if(!shaft)return;
        lampLevel=Mathf.MoveTowards(lampLevel,visible?1:0,dt/.58f);
        if(lampLevel<=0){Extinguish();return;}
        bool starting=!shaftRenderer.enabled;
        shaftRenderer.enabled=true;
        var lens=Lens;
        var target=TrackedCar?TrackedCar.transform.position+TrackedCar.transform.up*.68f:SearchPoint;
        if(starting){
            LitSince=now;
            aimPoint=target;
            axis=(aimPoint-lens).normalized;
        }
        // Limit the footprint in metres as well as the gimbal in degrees. A small
        // turn at grazing incidence would otherwise throw the pool across a block.
        float sweepSpeed=TrackedCar?Mathf.Max(58,TrackedCar.VisualVelocity.magnitude+20):speed+22;
        aimPoint=Vector3.MoveTowards(aimPoint,target,sweepSpeed*dt);
        var delta=aimPoint-lens;
        float ground=fleet.WaterLevel;
        float minimumSlope=TrackedCar?TrackingSlope(lens.y-target.y):Mathf.Max(.11f,(lens.y-ground+3)/275f);
        delta.y=Mathf.Min(delta.y,-minimumSlope*new Vector2(delta.x,delta.z).magnitude-.01f);
        axis=Vector3.RotateTowards(axis,delta.normalized,Mathf.Deg2Rad*88*dt,0);
        // Keep the pool behind a vehicle on the visible road rather than stopping
        // the cone in the roof. A car's shell receives the light at its own depth.
        var road=GroundPoint(lens,axis,ground);
        float reach=Vector3.Distance(lens,road);
        float width=Mathf.Clamp(reach*.31f,5.6f,12f);
        var receiverPoint=road;
        var receiverNormal=Vector3.up;
        Receiver(lens,road,width*.5f,ref receiverPoint,ref receiverNormal);
        BeamTarget=receiverPoint;
        reach=Vector3.Distance(lens,receiverPoint);
        width=Mathf.Clamp(reach*.31f,5.6f,12f);
        // The far edge of an oblique pool lies past its centre along the axis.
        // A box ending at the central ray would cut the pool in half.
        float incidence=Mathf.Max(.10f,-Vector3.Dot(receiverNormal,axis));
        float padding=Mathf.Min(58f,.5f*width*Mathf.Sqrt(Mathf.Max(0,1-incidence*incidence))/incidence+.35f);
        float length=reach+padding;
        shaft.SetPositionAndRotation(lens+axis*(length*.5f),Quaternion.FromToRotation(Vector3.up,axis));
        shaft.localScale=new Vector3(width,length,width);
        beamProperties.SetVector(StopPlane,new Vector4(receiverNormal.x,receiverNormal.y,receiverNormal.z,
            -Vector3.Dot(receiverNormal,receiverPoint)+.10f));
        beamProperties.SetFloat(LampGain,Mathf.SmoothStep(0,1,lampLevel));
        shaftRenderer.SetPropertyBlock(beamProperties);
        signalRenderer.SetPropertyBlock(beamProperties);
    }

    static Vector3 GroundPoint(Vector3 lens,Vector3 direction,float height)
        =>lens+direction*(Mathf.Max(1,lens.y-height)/Mathf.Max(.015f,-direction.y));

    struct Contact {public Vector3 point,normal;}

    Contact Trace(Vector3 lens,Vector3 ground){
        // Roads, bridges and both banks have colliders. The reservoir is a flat
        // rendered mesh and supplies the terminal height where there is no hit.
        var axis=(ground-lens).normalized;
        float length=Vector3.Distance(lens,ground)+3/Mathf.Max(.08f,-axis.y);
        var hit=new Contact{point=ground,normal=Vector3.up};
        if(StaticHit(lens,axis,length,out var solid)){hit.point=solid.point;hit.normal=solid.normal;}
        if(path.airspace && path.airspace.TryObstruction(course.transform.InverseTransformPoint(lens),
            course.transform.InverseTransformPoint(hit.point),out var block,out var normal)){
            hit.point=course.transform.TransformPoint(block);
            hit.normal=course.transform.TransformDirection(normal).normalized;
        }
        if(Vector3.Dot(hit.normal,axis)>0)hit.normal=-hit.normal;
        return hit;
    }

    void Receiver(Vector3 lens,Vector3 road,float radius,ref Vector3 point,ref Vector3 normal){
        var hit=Trace(lens,road);
        // A fence post may cover the centre ray while both sides still light the
        // asphalt. Clip the whole cone only for a receiver spanning its footprint.
        float streetY=course.transform.position.y;
        if(hit.point.y>streetY+.75f){
            var side=Vector3.Cross(Vector3.up,road-lens);
            if(side.sqrMagnitude<.001f)side=transform.right;
            side=side.normalized*(radius*.76f);
            var left=Trace(lens,road-side);var right=Trace(lens,road+side);
            if(left.point.y<streetY+.55f && right.point.y<streetY+.55f){
                var surface=left.point.y>=right.point.y?left:right;
                var ray=(road-lens).normalized;
                float dot=Vector3.Dot(ray,surface.normal);
                if(dot<-.015f){
                    float t=Vector3.Dot(surface.point-lens,surface.normal)/dot;
                    point=lens+ray*Mathf.Clamp(t,0,Vector3.Distance(lens,road));
                    normal=surface.normal;return;
                }
            }
        }
        point=hit.point;normal=hit.normal;
    }

    void OnEnable(){if(fleet && path && !joined){joined=fleet.Join(this,course);nextPose=0;nearEye=true;}}
    void OnDisable(){
        if(joined && fleet)fleet.Leave(this);
        joined=false;TrackedCar=null;nextInspection=0;
        Extinguish();
        if(signalRenderer)signalRenderer.enabled=false;
        if(body)body.enabled=false;
    }

}
}

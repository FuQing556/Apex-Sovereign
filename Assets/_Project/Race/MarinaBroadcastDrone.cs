using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Apex {
public sealed class MarinaBroadcastDrone : MonoBehaviour {
    // The two authored anchor points choose separate stretches of the circuit.
    public Vector3 sweep;
    public float across=7,period=40,phase;
    static readonly int StopPlane=Shader.PropertyToID("_PatrolStopPlane");
    readonly RaycastHit[] hits=new RaycastHit[12];
    MaterialPropertyBlock beamProperties;
    Circuit circuit;
    int station;
    float step;
    Transform shaft;
    MeshRenderer shaftRenderer,signalRenderer;
    Mesh signalMesh;
    Material signalMaterial;
    Vector3 receiverNormal=Vector3.up,receiverPoint;
    float nextSurvey;
    Camera observer;

    void Start(){
        circuit=GetComponentInParent<Circuit>();
        if(!circuit || circuit.mapCenterline==null || circuit.mapCenterline.Length<3){enabled=false;return;}
        var line=circuit.mapCenterline;
        float best=float.MaxValue;
        for(int i=0;i<line.Length;i++){
            var d=line[i]-transform.position;
            float sq=d.x*d.x+d.z*d.z;
            if(sq<best){best=sq;station=i;}
        }
        step=Mathf.Max(.5f,Vector3.Distance(line[station],line[(station+1)%line.Length]));
        var beamMat=Resources.Load<Material>("MarinaPatrolShaft");
        var signalShader=Resources.Load<Shader>("MarinaPatrolSignals");
        if(!beamMat || !signalShader){Debug.LogError("Missing Marina drone optics.",this);enabled=false;return;}
        beamProperties=new MaterialPropertyBlock();
        signalMaterial=new Material(signalShader){name="Patrol navigation lights and rotors"};
        signalMesh=MakeSignals();
        signalRenderer=Part("Navigation lights and propellers",signalMesh,signalMaterial);
        shaftRenderer=Part("Gimballed inspection light",Resources.GetBuiltinResource<Mesh>("Cube.fbx"),beamMat);
        shaft=shaftRenderer.transform;
        Pose(Time.timeSinceLevelLoad,true);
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

    static Mesh MakeSignals(){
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

    Vector3 Road(float metres,out Vector3 forward){
        var line=circuit.mapCenterline;
        float sample=Mathf.Repeat(station+metres/step,line.Length);
        int i=(int)sample;
        var a=line[i];var b=line[(i+1)%line.Length];
        // Use neighbouring chords for a smooth heading at a centreline sample.
        var before=b-line[(i-1+line.Length)%line.Length];
        var after=line[(i+2)%line.Length]-a;
        forward=Vector3.Lerp(before,after,sample-i);forward.y=0;forward.Normalize();
        return Vector3.Lerp(a,b,sample-i);
    }

    float RouteDistance(float angle)=>23+sweep.magnitude*1.35f*Mathf.Cos(angle)+5*Mathf.Sin(2*angle+.45f);

    Vector3 Flight(float angle){
        var road=Road(RouteDistance(angle),out var forward);
        float cross=across*(.72f*Mathf.Sin(angle)+.16f*Mathf.Sin(3*angle+.9f));
        return road+Vector3.Cross(Vector3.up,forward)*cross+
               Vector3.up*(13.2f+1.35f*Mathf.Sin(2*angle-.6f)+.43f*Mathf.Sin(3*angle));
    }

    void Update()=>Pose(Time.timeSinceLevelLoad,false);

    void Pose(float seconds,bool resurvey){
        if(!shaft)return;
        float angle=phase+seconds*2*Mathf.PI/Mathf.Max(8,period);
        var position=Flight(angle);
        var direction=Flight(angle+.025f)-Flight(angle-.025f);
        transform.SetPositionAndRotation(position,Quaternion.LookRotation(direction,Vector3.up)*
            Quaternion.Euler(2.6f*Mathf.Sin(angle*2),0,9*Mathf.Cos(angle-.4f)));
        if(!observer || !observer.isActiveAndEnabled)observer=Camera.main;
        float distanceSq=observer?(observer.transform.position-position).sqrMagnitude:0;
        signalRenderer.enabled=distanceSq<260*260;
        shaftRenderer.enabled=distanceSq<165*165;
        if(!shaftRenderer.enabled){nextSurvey=0;return;}

        // Aim in track coordinates, independently of the tilting airframe.
        float travel=RouteDistance(angle);
        var target=Road(travel+6+9*Mathf.Sin(seconds*.43f+phase),out var forward);
        target+=Vector3.Cross(Vector3.up,forward)*(4.2f*Mathf.Sin(seconds*.58f+phase)+1.9f*Mathf.Sin(angle));
        var lens=transform.TransformPoint(new Vector3(0,-.39f,.16f));
        var delta=target-lens;float range=delta.magnitude;var axis=delta/range;
        if(resurvey || seconds>=nextSurvey){
            nextSurvey=seconds+.08f;
            receiverNormal=Vector3.up;receiverPoint=target;
            // This central ray stops the entire bundle at a canopy, road or parapet.
            // Cars inside the bundle receive light at their rendered surface depth.
            var physics=gameObject.scene.GetPhysicsScene();
            int count=physics.Raycast(lens,axis,hits,range+5,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float nearest=float.MaxValue;
            for(int i=0;i<count;i++){
                var h=hits[i];
                if(h.rigidbody || h.distance>=nearest || Vector3.Dot(h.normal,axis)>-.085f)continue;
                nearest=h.distance;receiverPoint=h.point;receiverNormal=h.normal;
            }
        }
        float length=range+6;
        shaft.SetPositionAndRotation(lens+axis*(length*.5f),Quaternion.FromToRotation(Vector3.up,axis));
        float width=length*.43f;
        shaft.localScale=new Vector3(width,length,width);
        beamProperties.SetVector(StopPlane,new Vector4(receiverNormal.x,receiverNormal.y,receiverNormal.z,-Vector3.Dot(receiverNormal,receiverPoint)+.075f));
        shaftRenderer.SetPropertyBlock(beamProperties);
    }

    void OnDisable(){if(shaftRenderer)shaftRenderer.enabled=false;if(signalRenderer)signalRenderer.enabled=false;}
    void OnDestroy(){if(signalMesh)Destroy(signalMesh);if(signalMaterial)Destroy(signalMaterial);}
}
}

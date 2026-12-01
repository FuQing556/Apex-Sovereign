using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Apex {
[DefaultExecutionOrder(180), RequireComponent(typeof(Circuit))]
public sealed class MarinaRainEffects : MonoBehaviour {
    const int Columns=17, DropsPerCell=12;
    const float CellWidth=4f;
    struct Column { public bool valid; public Vector2Int cell; public float height; }
    struct TyreTrail {
        public RaceCar car;
        public int generation;
        public Vector3 last;
        public float carry;
    }
    readonly Column[] columns=new Column[Columns*Columns];
    readonly float[] heights=new float[Columns*Columns];
    readonly RaycastHit[] hits=new RaycastHit[12];
    readonly TyreTrail[] tyreTrails=new TyreTrail[16];
    static readonly int[] LampIds={Shader.PropertyToID("_RainLampA"),Shader.PropertyToID("_RainLampB"),Shader.PropertyToID("_RainLampC")};
    readonly System.Random random=new System.Random(7919);

    Transform volume;
    Mesh rainMesh,ringMesh;
    Material rain,water;
    Texture2D shelter;
    Texture2D wearSurvey;
    ParticleSystem splashes,spray;
    Camera view;
    Circuit circuit;
    RaceSession session;
    MarinaFloodlights lightingRig;
    PhysicsScene physicsScene;
    float amount,roadY,splashCarry,nextLights;
    Vector3 lastView;
    Quaternion lastRotation;
    static readonly int PreviousToCurrent=Shader.PropertyToID("_RainPreviousToCurrent");
    const float Exposure=.022f;
    Vector2Int firstCell;
    bool validGrid,validView;

    public void SetRain(float intensity) {
        amount=Mathf.Clamp01(intensity);
        if(!Application.isPlaying)return;
        if(amount<=0){
            if(volume){
                splashes.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                spray.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                volume.gameObject.SetActive(false);
            }
            enabled=false;
            return;
        }
        enabled=true;
    }

    void OnDisable(){
        if(volume)volume.gameObject.SetActive(false);
        validGrid=validView=false;
        splashCarry=0;
        System.Array.Clear(tyreTrails,0,tyreTrails.Length);
    }

    float Range(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());

    void Prepare(){
        circuit=GetComponent<Circuit>();lightingRig=GetComponent<MarinaFloodlights>();
        if(lightingRig && lightingRig.roadSurface)wearSurvey=lightingRig.roadSurface.GetTexture("_WearSurvey") as Texture2D;
        physicsScene=gameObject.scene.GetPhysicsScene();
        roadY=circuit.grid?circuit.grid.position.y-.35f:transform.position.y;
        var fieldShader=Resources.Load<Shader>("MarinaFallingRain");
        var waterShader=Resources.Load<Shader>("MarinaWaterDrops");
        if(!fieldShader || !waterShader){Debug.LogError("Missing Marina Bay precipitation shaders.",this);enabled=false;return;}
        rain=new Material(fieldShader){name="Marina falling rain"};
        rain.SetVector("_RainVelocity",new Vector4(2.15f,-10.2f,-1.18f,Exposure));
        water=new Material(waterShader){name="Marina surface water"};
        var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        water.SetFloat("_RainSoftDepth",pipeline && pipeline.supportsCameraDepthTexture?1:0);
        water.SetFloat("_RainRoadHeight",roadY);
        var node=new GameObject("Marina rain volume");
        volume=node.transform;volume.SetParent(transform,false);
        rainMesh=MakeDrops();
        node.AddComponent<MeshFilter>().sharedMesh=rainMesh;
        var renderer=node.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=rain;ConfigureRenderer(renderer);
        shelter=new Texture2D(Columns,Columns,TextureFormat.RFloat,false,true){
            name="Local rain landing heights",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        rain.SetTexture("_RainShelter",shelter);
        ringMesh=new Mesh{name="Horizontal raindrop impact"};
        ringMesh.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)};
        ringMesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
        ringMesh.triangles=new[]{0,1,2,0,2,3};
        splashes=MakeEmitter("Raindrop impacts",true);
        spray=MakeEmitter("Wheel water spray",false);
        session=FindAnyObjectByType<RaceSession>();
    }

    static Mesh MakeDrops(){
        int count=Columns*Columns*DropsPerCell;
        var positions=new Vector3[count*4];var uv=new Vector2[count*4];var indices=new int[count*6];
        var corners=new[]{new Vector2(-1,-.5f),new Vector2(-1,.5f),new Vector2(1,.5f),new Vector2(1,-.5f)};
        int quad=0;
        for(int z=0;z<Columns;z++)for(int x=0;x<Columns;x++)for(int k=0;k<DropsPerCell;k++,quad++){
            int i=quad*4,t=quad*6;
            for(int a=0;a<4;a++){positions[i+a]=new Vector3(x,k,z);uv[i+a]=corners[a];}
            indices[t]=i;indices[t+1]=i+1;indices[t+2]=i+2;indices[t+3]=i;indices[t+4]=i+2;indices[t+5]=i+3;
        }
        var mesh=new Mesh{name="Marina rain streak cells",vertices=positions,uv=uv,triangles=indices};
        mesh.bounds=new Bounds(Vector3.zero,new Vector3(84,70,84));
        mesh.UploadMeshData(true);
        return mesh;
    }

    static void ConfigureRenderer(Renderer r){
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }
    ParticleSystem MakeEmitter(string label,bool rings){
        var node=new GameObject(label);node.transform.SetParent(volume,false);
        var ps=node.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.playOnAwake=false;
        main.maxParticles=rings?100:640;main.startLifetime=1;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
        var rate=ps.emission;rate.enabled=false;var shape=ps.shape;shape.enabled=false;
        var size=ps.sizeOverLifetime;size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,rings?.23f:.42f,1,rings?1.22f:1.55f));
        var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(rings?.75f:.30f,0),new GradientAlphaKey(1,.16f),new GradientAlphaKey(0,1)});
        var fade=ps.colorOverLifetime;fade.enabled=true;fade.color=gradient;
        var renderer=node.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=water;
        if(rings){renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=ringMesh;renderer.alignment=ParticleSystemRenderSpace.World;}
        else{
            renderer.renderMode=ParticleSystemRenderMode.Billboard;renderer.sortMode=ParticleSystemSortMode.Distance;
            renderer.pivot=new Vector3(0,.13f,0);
        }
        var props=new MaterialPropertyBlock();props.SetFloat("_RainRipple",rings?1:0);renderer.SetPropertyBlock(props);
        ConfigureRenderer(renderer);ps.Play(false);return ps;
    }

    float ReadHeight(Vector2Int cell){
        var position=new Vector3((cell.x+.5f)*CellWidth,roadY+220,(cell.y+.5f)*CellWidth);
        int count=physicsScene.Raycast(position,Vector3.down,hits,230,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        float highest=roadY-4.1f;
        for(int i=0;i<count;i++)if(!hits[i].rigidbody && hits[i].normal.y>.2f)highest=Mathf.Max(highest,hits[i].point.y);
        return highest;
    }

    void UpdateShelter(Vector3 position){
        var origin=new Vector2Int(Mathf.FloorToInt(position.x/CellWidth)-Columns/2,Mathf.FloorToInt(position.z/CellWidth)-Columns/2);
        if(validGrid && origin==firstCell)return;
        firstCell=origin;validGrid=true;
        for(int z=0;z<Columns;z++)for(int x=0;x<Columns;x++){
            var cell=origin+new Vector2Int(x,z);
            int row=(cell.y%Columns+Columns)%Columns,col=(cell.x%Columns+Columns)%Columns;
            ref Column cached=ref columns[row*Columns+col];
            if(!cached.valid || cached.cell!=cell)cached=new Column{valid=true,cell=cell,height=ReadHeight(cell)};
            heights[z*Columns+x]=cached.height;
        }
        shelter.SetPixelData(heights,0);shelter.Apply(false,false);
        rain.SetVector("_RainGrid",new Vector4(origin.x,origin.y,CellWidth,roadY));
    }

    void LightPoles(Vector3 position){
        if(lightingRig==null || lightingRig.fixtures==null || lightingRig.fixtures.Length<3)return;
        int nearest=0;float best=float.MaxValue;
        var lights=lightingRig.fixtures;
        for(int i=0;i<lights.Length;i++){
            float d=(position-lights[i]).sqrMagnitude;
            if(d<best){best=d;nearest=i;}
        }
        for(int j=0;j<3;j++){
            int idx=(nearest+j-1+lights.Length)%lights.Length;var p=lights[idx];
            var lamp=new Vector4(p.x,p.y,p.z,idx%9<3?1:-1);
            rain.SetVector(LampIds[j],lamp);water.SetVector(LampIds[j],lamp);
        }
    }

    void RoadImpacts(float dt,Vector3 pos){
        var ahead=Vector3.ProjectOnPlane(view.transform.forward,Vector3.up).normalized;
        var across=Vector3.Cross(Vector3.up,ahead);
        splashCarry+=dt*180*amount;
        int n=Mathf.FloorToInt(splashCarry);splashCarry-=n;
        for(int i=0;i<n;i++){
            float d=Range(1.5f,25);
            var site=pos+ahead*d+across*Range(-1,1)*(2+d*.65f);
            // Query each impact, so kerbs and the bridge meet the actual splash.
            // A car or dry obstacle above the road intercepts it before it reaches the asphalt.
            site.y=roadY+24;
            if(!physicsScene.Raycast(site,Vector3.down,out var hit,32,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
               hit.normal.y<.75f || !hit.collider.TryGetComponent<TyreSurface>(out var surface) ||
               (surface.cover!=RoadCover.Asphalt && surface.cover!=RoadCover.Kerb))continue;
            // The road collider carries the same lateral / lap-metre UV as the
            // visible asphalt. Pooled water supports a ripple; draining stone
            // only throws a small, short-lived crown.
            float basin=.35f;
            if(wearSurvey && wearSurvey.isReadable && hit.collider is MeshCollider){
                Vector2 uv=hit.textureCoord;
                basin=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.27f,.75f,wearSurvey.GetPixelBilinear(uv.x,uv.y/4450f).b));
            }
            var emit=new ParticleSystem.EmitParams{
                position=hit.point+hit.normal*.022f,velocity=Vector3.zero,rotation3D=Quaternion.FromToRotation(Vector3.up,hit.normal).eulerAngles,
                startSize=Range(.10f,.26f)*Mathf.Lerp(.74f,1.22f,basin),
                startLifetime=Range(.14f,.24f)*Mathf.Lerp(.73f,1.4f,basin),
                startColor=new Color(basin,Range(0,1),1,Range(.30f,.63f)*amount)};
            splashes.Emit(emit,1);
        }
    }

    void WheelSpray(RaceCar car,int slot,float dt,Vector3 observer){
        if(!car || !car.Chassis || (car.transform.position-observer).sqrMagnitude>74*74){
            for(int i=0;i<4;i++)tyreTrails[slot*4+i]=default;
            return;
        }
        for(int wheel=0;wheel<4;wheel++){
            ref TyreTrail trail=ref tyreTrails[slot*4+wheel];
            if(!car.TyreContact(wheel,out var contact,out var point,out var normal,out _) ||
               (contact.cover!=RoadCover.Asphalt && contact.cover!=RoadCover.Kerb)){trail=default;continue;}
            var velocity=Vector3.ProjectOnPlane(car.VisualVelocity,normal);
            float speed=velocity.magnitude;
            float wet=amount*Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,30,speed));
            if(trail.car!=car || trail.generation!=car.ResetGeneration || (trail.last-point).sqrMagnitude>Mathf.Pow(1.2f+speed*dt*2,2)){
                trail=new TyreTrail{car=car,generation=car.ResetGeneration,last=point};
            }
            float budget=dt*60*wet;
            float total=trail.carry+budget;int count=Mathf.FloorToInt(total);
            var outward=Vector3.ProjectOnPlane(car.transform.right*(wheel%2==0?-1:1),normal).normalized;
            for(int j=0;j<count;j++){
                float fraction=(j+1-trail.carry)/budget;
                bool spatter=random.Next(6)==0;
                var wakeVelocity=velocity*Range(.035f,.13f)+outward*Range(.8f,3.2f)*wet+normal*Range(.48f,2.30f)*wet;
                float age=(1-fraction)*dt;
                var e=new ParticleSystem.EmitParams{
                    position=Vector3.Lerp(trail.last,point,fraction)+normal*.10f+outward*.045f+wakeVelocity*age,
                    velocity=wakeVelocity,startLifetime=(spatter?Range(.16f,.29f):Range(.31f,.60f))-age,
                    startSize=(spatter?Range(.16f,.32f):Range(.42f,.80f))*(.55f+.86f*wet),rotation=Range(-40,40),
                    startColor=new Color(spatter?0:1,Range(0,1),1,Range(.18f,.34f)*wet)};
                spray.Emit(e,1);
            }
            trail.last=point;trail.carry=total-count;
        }
    }

    // Map a drop at shutter-open to the same line of sight in the current
    // camera. Translation and rotation both come from the rendered camera.
    void UpdateShutter(Vector3 position,Quaternion rotation,float dt,bool cut){
        if(!cut && dt>0){
            float fraction=Exposure/dt;
            var displacement=(position-lastView)*fraction;
            var turn=Quaternion.SlerpUnclamped(Quaternion.identity,rotation*Quaternion.Inverse(lastRotation),fraction);
            var motion=Matrix4x4.Rotate(turn);
            Vector3 offset=position-turn*(position-displacement);
            motion.SetColumn(3,new Vector4(offset.x,offset.y,offset.z,1));
            rain.SetMatrix(PreviousToCurrent,motion);
        }else if(cut)rain.SetMatrix(PreviousToCurrent,Matrix4x4.identity);
        lastView=position;lastRotation=rotation;
    }

    void LateUpdate(){
        if(amount<=0)return;
        if(!volume){Prepare();if(!volume)return;}
        if(!view || !view.isActiveAndEnabled)view=Camera.main;
        if(!view){volume.gameObject.SetActive(false);validView=false;return;}
        if(!volume.gameObject.activeSelf){volume.gameObject.SetActive(true);splashes.Play(false);spray.Play(false);}
        var pos=view.transform.position;
        float dt=Time.deltaTime;
        var rotation=view.transform.rotation;
        bool jumped=!validView || (pos-lastView).sqrMagnitude>18*18 || dt>.4f || Quaternion.Angle(lastRotation,rotation)>55f;
        if(jumped){
            splashes.Clear(false);spray.Clear(false);
            System.Array.Clear(tyreTrails,0,tyreTrails.Length);
        }
        UpdateShutter(pos,rotation,dt,jumped);
        validView=true;volume.position=pos;
        UpdateShelter(pos);
        rain.SetFloat("_RainIntensity",amount);
        if(Time.unscaledTime>=nextLights || jumped){nextLights=Time.unscaledTime+.15f;LightPoles(pos);}
        if(dt<=0)return;
        dt=Mathf.Min(dt,.1f);
        RoadImpacts(dt,pos);
        if(!session)return;
        if(session.Grid!=null){
            var entries=session.Grid.entries;
            for(int i=0;i<Mathf.Min(4,entries.Length);i++)WheelSpray(entries[i].car,i,dt,pos);
        }else WheelSpray(session.Car,0,dt,pos);
    }

    void OnDestroy(){
        if(rainMesh)Destroy(rainMesh);if(ringMesh)Destroy(ringMesh);
        if(rain)Destroy(rain);if(water)Destroy(water);if(shelter)Destroy(shelter);
        if(volume)Destroy(volume.gameObject);
    }
}
}

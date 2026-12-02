using UnityEngine;
using Unity.Collections;
using Unity.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Apex {
[DefaultExecutionOrder(180), RequireComponent(typeof(Circuit))]
public sealed class MarinaRainEffects : MonoBehaviour {
    const int Columns=11;
    const float CellWidth=5f;
    static readonly ProfilerMarker UpdateCost=new("Apex.Marina.RainUpdate");
    struct Column { public bool valid; public Vector2Int cell; public Color32 sample; }
    struct TyreTrail {
        public RaceCar car;
        public int generation;
        public Vector3 last;
        public float carry;
    }
    readonly Column[] columns=new Column[Columns*Columns];
    readonly Color32[] fallbackPixels=new Color32[Columns*Columns];
    readonly RaycastHit[] hits=new RaycastHit[12];
    readonly TyreTrail[] tyreTrails=new TyreTrail[16];
    static readonly int[] LampIds={Shader.PropertyToID("_RainLampA"),Shader.PropertyToID("_RainLampB"),Shader.PropertyToID("_RainLampC")};
    static readonly int PuddleMap=Shader.PropertyToID("_MarinaPuddleMap");
    static readonly int PuddleUV=Shader.PropertyToID("_MarinaPuddleUV");
    static readonly int PuddleLevel=Shader.PropertyToID("_MarinaPuddleLevel");
    static readonly int PuddleProfile=Shader.PropertyToID("_MarinaPuddleProfile");
    readonly System.Random random=new System.Random(7919);

    Transform volume;
    readonly Mesh[] fields=new Mesh[2];
    Mesh ringMesh;
    MarinaWheelSheets sheets;
    MeshFilter fieldFilter;
    Material rain,water;
    Texture2D shelter,localShelter;
    Vector2 groundOrigin;
    float groundCell;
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
    const float Exposure=.016f;
    internal static readonly Vector3 FallVelocity=new(4.8f,-11f,-3.8f);
    readonly MarinaCarWater carWater=new();
    Vector2Int firstCell;
    bool validGrid,validView,detailed,filling;
    int splashDirection;

    public void SetQuality(bool full){
        if(detailed==full)return;
        detailed=full;
        if(fieldFilter)SelectField();
        if(spray){var main=spray.main;main.maxParticles=SprayCapacity;}
    }
    // The sheet carries the bulk water; these particles are only the fine, airborne end.
    int SprayCapacity=>detailed?96:64;
    void SelectField(){
        int index=detailed?1:0;
        if(!fields[index])fields[index]=MakeDrops(detailed?9:5);
        fieldFilter.sharedMesh=fields[index];
    }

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

    void OnEnable(){
        if(shelter)SetMapRegion(shelter);
    }

    void OnDisable(){
        if(shelter && Shader.GetGlobalTexture(PuddleMap)==shelter){
            Shader.SetGlobalTexture(PuddleMap,Texture2D.blackTexture);
            Shader.SetGlobalVector(PuddleUV,Vector4.zero);
        }
        if(volume)volume.gameObject.SetActive(false);
        validGrid=validView=false;
        splashCarry=0;
        System.Array.Clear(tyreTrails,0,tyreTrails.Length);
        sheets?.Clear();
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
        rain.SetVector("_RainVelocity",new Vector4(FallVelocity.x,FallVelocity.y,FallVelocity.z,Exposure));
        water=new Material(waterShader){name="Marina surface water"};
        var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        water.SetFloat("_RainSoftDepth",pipeline && pipeline.supportsCameraDepthTexture?1:0);
        water.SetFloat("_RainRoadHeight",roadY);
        var node=new GameObject("Marina rain volume");
        volume=node.transform;volume.SetParent(transform,false);
        fieldFilter=node.AddComponent<MeshFilter>();SelectField();
        var renderer=node.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=rain;ConfigureRenderer(renderer);
        shelter=Resources.Load<Texture2D>("MarinaRainGround");
        var map=MarinaRainMap.SurveyBounds(circuit.mapCenterline);
        if(shelter && shelter.isReadable && shelter.format==TextureFormat.RGBA32 && shelter.width==map.width && shelter.height==map.height){
            groundCell=MarinaRainMap.Cell;
            groundOrigin=new Vector2(map.x,map.y)*groundCell;
            SetMapRegion(shelter);
        }else{
            localShelter=new Texture2D(Columns,Columns,TextureFormat.RGBA32,false,true){
                name="Local rain landing heights",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            shelter=localShelter;groundCell=CellWidth;
        }
        rain.SetTexture("_RainShelter",shelter);
        ringMesh=new Mesh{name="Horizontal raindrop impact"};
        ringMesh.vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)};
        ringMesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
        ringMesh.triangles=new[]{0,1,2,0,2,3};
        sheets=new MarinaWheelSheets(volume,water);
        splashes=MakeEmitter("Raindrop impacts",true);
        spray=MakeEmitter("Wheel water spray",false);
        session=FindAnyObjectByType<RaceSession>();
    }

    static Mesh MakeDrops(int dropsPerCell){
        int count=Columns*Columns*dropsPerCell;
        var positions=new Vector3[count*4];var uv=new Vector2[count*4];var indices=new int[count*6];
        var corners=new[]{new Vector2(-1,-.5f),new Vector2(-1,.5f),new Vector2(1,.5f),new Vector2(1,-.5f)};
        int quad=0;
        for(int z=0;z<Columns;z++)for(int x=0;x<Columns;x++)for(int k=0;k<dropsPerCell;k++,quad++){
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
        main.startSize3D=!rings;
        if(!rings)main.gravityModifier=.32f;
        main.maxParticles=rings?100:SprayCapacity;main.startLifetime=1;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
        var rate=ps.emission;rate.enabled=false;var shape=ps.shape;shape.enabled=false;
        var size=ps.sizeOverLifetime;size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,rings?.23f:.55f,1,rings?1.22f:1.60f));
        var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(rings?.75f:0,0),new GradientAlphaKey(1,rings?.16f:.28f),new GradientAlphaKey(0,1)});
        var fade=ps.colorOverLifetime;fade.enabled=true;fade.color=gradient;
        var renderer=node.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=water;
        if(rings){renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=ringMesh;renderer.alignment=ParticleSystemRenderSpace.World;}
        else{
            renderer.renderMode=ParticleSystemRenderMode.Billboard;
            renderer.alignment=ParticleSystemRenderSpace.View;renderer.sortMode=ParticleSystemSortMode.Distance;
        }
        var props=new MaterialPropertyBlock();props.SetFloat("_WaterShape",rings?1:0);renderer.SetPropertyBlock(props);
        ConfigureRenderer(renderer);ps.Play(false);return ps;
    }

    void SetMapRegion(Texture2D map){
        var uv=new Vector4(groundOrigin.x,groundOrigin.y,1/(groundCell*map.width),1/(groundCell*map.height));
        rain.SetVector("_RainShelterUV",uv);
        Shader.SetGlobalVector(PuddleUV,uv);
        Shader.SetGlobalVector(PuddleLevel,new Vector4(roadY-16,.5f/map.width,.5f/map.height,0));
        Shader.SetGlobalVector(PuddleProfile,MarinaRainMap.PuddleProfile);
        Shader.SetGlobalTexture(PuddleMap,map);
    }

    void UpdateShelter(Vector3 position){
        var origin=new Vector2Int(Mathf.FloorToInt(position.x/CellWidth)-Columns/2,Mathf.FloorToInt(position.z/CellWidth)-Columns/2);
        if(validGrid && origin==firstCell && !filling)return;
        rain.SetVector("_RainGrid",new Vector4(origin.x,origin.y,CellWidth,roadY));
        firstCell=origin;validGrid=true;
        if(!localShelter)return;
        // Legacy / missing survey: keep uncovered columns hidden until this
        // small rolling cache can fill them, even after a camera teleport.
        int budget=12;filling=false;
        for(int z=0;z<Columns;z++)for(int x=0;x<Columns;x++){
            var cell=origin+new Vector2Int(x,z);
            int row=(cell.y%Columns+Columns)%Columns,col=(cell.x%Columns+Columns)%Columns;
            ref Column cached=ref columns[row*Columns+col];
            if(!cached.valid || cached.cell!=cell){
                if(budget==0){fallbackPixels[z*Columns+x]=new Color32(255,255,0,255);filling=true;continue;}
                budget--;
                var p=new Vector3((cell.x+.5f)*CellWidth,0,(cell.y+.5f)*CellWidth);
                cached=new Column{valid=true,cell=cell,sample=MarinaRainMap.Survey(physicsScene,gameObject.scene,hits,p,roadY,wearSurvey)};
            }
            fallbackPixels[z*Columns+x]=cached.sample;
        }
        groundOrigin=new Vector2(origin.x,origin.y)*CellWidth;
        localShelter.SetPixelData(fallbackPixels,0);localShelter.Apply(false,false);SetMapRegion(localShelter);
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

    bool RoadPoint(float x,float z,NativeArray<Color32> pixels,int width,int height,out float y,out Vector3 normal,out float basin){
        float u=(x-groundOrigin.x)/groundCell-.5f,v=(z-groundOrigin.y)/groundCell-.5f;
        int col=Mathf.FloorToInt(u),row=Mathf.FloorToInt(v);
        y=0;normal=Vector3.up;basin=0;
        if(col<0 || row<0 || col>=width-1 || row>=height-1)return false;
        int i=row*width+col;u-=col;v-=row;
        Color32 a=pixels[i],b=pixels[i+1],c=pixels[i+width],d=pixels[i+width+1];
        // Only interpolate continuous pieces of roadway. Never bridge across
        // a kerb, shelter or barrier with a fictitious water surface.
        if(a.b==0 || b.b==0 || c.b==0 || d.b==0)return false;
        float ha=a.r+a.g/256f,hb=b.r+b.g/256f,hc=c.r+c.g/256f,hd=d.r+d.g/256f;
        float slopeX=Mathf.Lerp(hb-ha,hd-hc,v),slopeZ=Mathf.Lerp(hc-ha,hd-hb,u);
        if(Mathf.Max(Mathf.Abs(slopeX),Mathf.Abs(slopeZ))>groundCell*.5f)return false;
        y=roadY-16+Mathf.Lerp(Mathf.Lerp(ha,hb,u),Mathf.Lerp(hc,hd,u),v);
        normal=new Vector3(-slopeX,groundCell,-slopeZ).normalized;
        basin=(Mathf.Lerp(Mathf.Lerp(a.b,b.b,u),Mathf.Lerp(c.b,d.b,u),v)-1)/254;
        return true;
    }

    readonly BoxCollider[] sourceBodies=new BoxCollider[4];
    readonly RaceCar[] sourceCars=new RaceCar[4];
    readonly Bounds[] vehicleFootprints=new Bounds[4];
    int CollectFootprints(){
        if(!session)return 0;
        int count=session.Grid!=null?Mathf.Min(4,session.Grid.entries.Length):1;
        int n=0;
        for(int i=0;i<count;i++){
            var car=session.Grid!=null?session.Grid.entries[i].car:session.Car;
            if(!car)continue;
            if(sourceCars[i]!=car){
                sourceCars[i]=car;sourceBodies[i]=car.GetComponent<BoxCollider>();
            }
            if(sourceBodies[i])vehicleFootprints[n++]=sourceBodies[i].bounds;
        }
        return n;
    }
    bool BelowCar(float x,float z,int count){
        for(int i=0;i<count;i++){
            var b=vehicleFootprints[i];
            if(Mathf.Abs(x-b.center.x)<b.extents.x && Mathf.Abs(z-b.center.z)<b.extents.z)return true;
        }
        return false;
    }
    void RoadImpacts(float dt,Vector3 pos){
        splashCarry+=dt*(detailed?144:72)*amount;
        int n=Mathf.FloorToInt(splashCarry);splashCarry-=n;
        if(n==0)return;
        var pixels=shelter.GetPixelData<Color32>(0);int width=shelter.width,height=shelter.height;
        int cars=CollectFootprints();
        for(int i=0;i<n;i++){
            float angle=((splashDirection++ & 7)+Range(0,1))*(Mathf.PI*.25f),radius=Range(2,21);
            float x=pos.x+Mathf.Cos(angle)*radius,z=pos.z+Mathf.Sin(angle)*radius;
            if(BelowCar(x,z,cars) || !RoadPoint(x,z,pixels,width,height,out float y,out var normal,out float basin))continue;
            var emit=new ParticleSystem.EmitParams{
                position=new Vector3(x,y,z)+normal*.022f,velocity=Vector3.zero,rotation3D=Quaternion.FromToRotation(Vector3.up,normal).eulerAngles,
                startSize=Range(.10f,.26f)*Mathf.Lerp(.74f,1.22f,basin),
                startLifetime=Range(.14f,.24f)*Mathf.Lerp(.73f,1.4f,basin),
                startColor=new Color(basin,Range(0,1),1,Range(.30f,.63f)*amount)};
            splashes.Emit(emit,1);
        }
    }

    float WaterFilm(Vector3 point,NativeArray<Color32> ground,int width,int height){
        // Same cell centres, linear sample and profile as StandingWater in MarinaNight.
        float u=(point.x-groundOrigin.x)/groundCell-.5f,v=(point.z-groundOrigin.y)/groundCell-.5f;
        int x=Mathf.FloorToInt(u),z=Mathf.FloorToInt(v);
        if(x<0 || z<0 || x>=width-1 || z>=height-1)return 0;
        int i=z*width+x;u-=x;v-=z;
        var a=ground[i];var b=ground[i+1];var c=ground[i+width];var d=ground[i+width+1];
        float basin=Mathf.Lerp(Mathf.Lerp(a.b,b.b,u),Mathf.Lerp(c.b,d.b,u),v)/255f;
        var profile=MarinaRainMap.PuddleProfile;
        if(basin<=profile.x)return 0;
        float h0=Mathf.Lerp(a.r+a.g/256f,b.r+b.g/256f,u);
        float h1=Mathf.Lerp(c.r+c.g/256f,d.r+d.g/256f,u);
        float heightError=Mathf.Abs(point.y-(roadY-16+Mathf.Lerp(h0,h1,v)));
        return Mathf.SmoothStep(0,1,Mathf.InverseLerp(profile.x,profile.y,basin))
              *(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(profile.z,profile.w,heightError)));
    }

    void WheelSpray(RaceCar car,int slot,float dt,Vector3 observer,NativeArray<Color32> ground){
        float distanceSq=car?(car.transform.position-observer).sqrMagnitude:float.MaxValue;
        const float far=58;
        if(!car || !car.Chassis || distanceSq>far*far){
            for(int i=0;i<4;i++){int index=slot*4+i;tyreTrails[index]=default;sheets.Reset(index);}
            return;
        }
        float proximity=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(16,far,Mathf.Sqrt(distanceSq)));
        float emission=Mathf.Lerp(14,detailed?45:28,proximity);
        var velocityWS=car.VisualVelocity;var carRight=car.transform.right;
        float staticWheelLoad=Mathf.Max(1,car.Chassis.mass*Physics.gravity.magnitude*.25f);
        int mapWidth=shelter.width,mapHeight=shelter.height;
        for(int wheel=0;wheel<4;wheel++){
            int index=slot*4+wheel;
            ref TyreTrail trail=ref tyreTrails[index];
            if(!car.TyreContact(wheel,out var contact,out var point,out var normal,out _) ||
               (contact.cover!=RoadCover.Asphalt && contact.cover!=RoadCover.Kerb)){sheets.Break(index);trail=default;continue;}
            var velocity=Vector3.ProjectOnPlane(car.Replica?velocityWS:car.Chassis.GetPointVelocity(point),normal);
            float speed=velocity.magnitude;
            if(trail.car!=car || trail.generation!=car.ResetGeneration || (trail.last-point).sqrMagnitude>Mathf.Pow(1.2f+speed*dt*2,2)){
                sheets.Reset(index);
                trail=new TyreTrail{car=car,generation=car.ResetGeneration,last=point,carry=Mathf.Repeat((wheel+.5f)*.37f+slot*.19f,1)};
            }
            if(speed<2.5f){sheets.Break(index);trail.last=point;continue;}
            float rolling=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.5f,24,speed));
            float scrub=Mathf.InverseLerp(1.5f,11,contact.slip);
            float load=Mathf.Clamp01(contact.load/staticWheelLoad-.62f);
            // These signals are present at remote and simulated wheels alike.
            // Hard braking transfers load to the fronts; a sliding rear can
            // still throw water independently without a front-axle assumption.
            float burst=Mathf.Clamp01(scrub*.80f+load*(car.BrakeLampsOn?.76f:.24f));
            // Schedule candidate contacts along the swept path. Sampling the
            // end of the frame and reusing it back along the path sprays dry
            // pavement on entry, and misses the back of a puddle on exit.
            float rate=emission*Mathf.Lerp(.5f,1,rolling);
            float budget=dt*rate;
            float total=trail.carry+budget;int count=Mathf.FloorToInt(total);
            var outward=Vector3.ProjectOnPlane(carRight*(wheel%2==0?-1:1),normal).normalized;
            bool following=(wheel>=2)==(Vector3.Dot(velocity,car.transform.forward)>0);
            // Keep the newest edge at the actual wheel, even at high rendered frame rates.
            // The last iteration updates just that edge without consuming a history sample.
            for(int j=0;j<=count;j++){
                bool tip=j==count;
                float fraction=tip?1:(j+1-trail.carry)/budget;
                var footprint=Vector3.Lerp(trail.last,point,fraction);
                float film=WaterFilm(footprint,ground,mapWidth,mapHeight);
                float wet=amount*rolling*film*proximity;
                float age=(1-fraction)*dt;
                if(wet>.008f && following)wet*=sheets.RemainingWater(slot*4+(wheel^2),footprint,Time.time-age);
                if(wet<.008f){sheets.Break(index);continue;}
                var row=new MarinaWheelSheets.Row{point=footprint,normal=normal,side=outward,velocity=velocity,
                    time=Time.time-age,water=wet,scrub=burst};
                if(tip){sheets.Tip(index,row);continue;}
                sheets.Add(index,row);
                if(Range(0,1)>(detailed?.37f:.27f)*wet)continue;
                // Fine spray loses the sheet's profile and spreads through the wheel wake.
                var wakeVelocity=velocity*Range(.23f,.39f)+outward*Range(1.8f,5.2f)*wet+normal*Range(.8f,2.6f)*wet;
                float radius=Range(.50f,.78f)*(1+.38f*burst);
                var e=new ParticleSystem.EmitParams{
                    position=footprint+normal*Range(.09f,.22f)+outward*Range(.18f,.48f)+wakeVelocity*age,
                    velocity=wakeVelocity,startLifetime=Range(.20f,.33f)-age,
                    startSize3D=new Vector3(radius*1.5f,radius,1),rotation=Range(-30,30),
                    startColor=new Color(burst,Range(0,1),1,wet*.42f)};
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
        using var sample=UpdateCost.Auto();
        if(!volume){Prepare();if(!volume)return;}
        carWater.Update(session);
        if(!view || !view.isActiveAndEnabled)view=Camera.main;
        if(!view){volume.gameObject.SetActive(false);validView=false;return;}
        if(!volume.gameObject.activeSelf){volume.gameObject.SetActive(true);splashes.Play(false);spray.Play(false);}
        var pos=view.transform.position;
        float dt=Time.deltaTime;
        var rotation=view.transform.rotation;
        bool jumped=!validView || (pos-lastView).sqrMagnitude>18*18 || dt>.4f || Quaternion.Angle(lastRotation,rotation)>55f;
        if(jumped){
            splashes.Clear(false);spray.Clear(false);
            sheets.Clear();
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
        var ground=shelter.GetPixelData<Color32>(0);
        if(session.Grid!=null){
            var entries=session.Grid.entries;
            for(int i=0;i<Mathf.Min(4,entries.Length);i++)WheelSpray(entries[i].car,i,dt,pos,ground);
        }else WheelSpray(session.Car,0,dt,pos,ground);
        sheets.Draw(Time.time);
    }

    void OnDestroy(){
        foreach(var field in fields)if(field)Destroy(field);
        if(ringMesh)Destroy(ringMesh);
        sheets?.Dispose();
        if(rain)Destroy(rain);if(water)Destroy(water);if(localShelter)Destroy(localShelter);
        if(volume)Destroy(volume.gameObject);
    }
}
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
    public static class VehicleArtCheck {
        sealed class Input : IDriver {
            public DriveCommand command;
            public DriveCommand Read()=>command;
        }
        [MenuItem("Apex/Art/Verify 31 wheel visuals in Play Mode")]
        public static void CheckMenu()=>Debug.Log(Run());
        [MenuItem("Apex/Art/Verify rear lamps in Play Mode")]
        public static void CheckLampMenu()=>Debug.Log(CheckRearLamps());
        [MenuItem("Apex/Art/Verify imported vehicle materials")]
        public static void CheckMaterialMenu()=>Debug.Log(CheckImportedMaterials());
        [MenuItem("Apex/Checks/Vehicles/Tyre plume spacing in Play Mode")]
        public static void CheckPlumeMenu()=>Debug.Log(CheckPlumeSpacing());
        public static string CheckPlumeSpacing(){
            if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode.");
            var scene=SceneManager.CreateScene("Tyre plume spacing "+Guid.NewGuid(),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var report=new List<string>();
            try{
                var prefab=AssetDatabase.LoadAssetAtPath<RaceCar>("Assets/_Project/Vehicles/Lynk155/Zhuzhou155Car.prefab");
                foreach(int fps in new[]{15,30,60}){
                    var car=UnityEngine.Object.Instantiate(prefab,Vector3.zero,Quaternion.identity,new InstantiateParameters{scene=scene});
                    car.MakeReplica();
                    var fx=car.GetComponent<TyreSlipPlume>();
                    ((Action)Delegate.CreateDelegate(typeof(Action),fx,"Start"))();
                    var step=(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),fx,"EmitContacts");
                    var smoke=fx.GetComponentInChildren<ParticleSystem>();
                    var particles=new ParticleSystem.Particle[smoke.main.maxParticles];
                    var frame=new NetCarFrame{rotation=Quaternion.identity,tyres=Enumerable.Repeat(Quaternion.identity,4).ToArray(),
                        wheels=new WheelPresentation[4],velocity=30*Vector3.forward,speed=30};
                    float dt=1f/fps;
                    int EmitAt(float position,RoadCover cover,float slip,bool grounded){
                        frame.position=new Vector3(0,0,position);car.transform.position=frame.position;
                        frame.wheels[0]=new WheelPresentation{load=grounded?3200:0,normal=Vector3.up,hub=.32f*Vector3.up,depth=.32f,cover=cover,slip=slip};
                        car.ShowReplica(frame,frame,1,0);
                        smoke.Clear(false);step(dt);return smoke.GetParticles(particles);
                    }
                    foreach(var cover in new[]{RoadCover.Asphalt,RoadCover.Grass}){
                        var positions=new List<float>();
                        for(int f=0;f<=fps;f++){
                            int n=EmitAt(30*f*dt,cover,cover==RoadCover.Grass?0:9,true);
                            for(int i=0;i<n;i++)if(particles[i].position.z>6 && particles[i].position.z<25)positions.Add(particles[i].position.z);
                        }
                        positions.Sort();float largest=0;
                        for(int i=1;i<positions.Count;i++)largest=Mathf.Max(largest,positions[i]-positions[i-1]);
                        if(positions.Count<25 || largest>.78f)throw new InvalidOperationException($"Broken plume on {cover} at {fps} fps: {positions.Count} origins, max {largest:F2} m.");
                        report.Add($"{cover} {fps} fps: {positions.Count} origins in 19 m, largest gap {largest:F2} m");
                    }
                    if(EmitAt(32,RoadCover.Air,14,false)!=0)throw new InvalidOperationException("Airborne tyre emitted smoke.");
                    // A brief clutch bite and a sustained burnout can have the same
                    // peak slip. Check both while the car is creeping in either direction.
                    foreach(int direction in new[]{1,-1}){
                        frame.resetGeneration++;frame.velocity=Vector3.forward*(2.5f*direction);frame.speed=2.5f;
                        float pos=37;int brief=0,held=0;
                        for(int j=0;j<Mathf.RoundToInt(.50f*fps);j++){
                            pos+=frame.velocity.z*dt;
                            brief+=EmitAt(pos,RoadCover.Asphalt,j*dt<.075f?6:0,true);
                        }
                        frame.resetGeneration++;
                        for(int j=0;j<fps;j++){
                            pos+=frame.velocity.z*dt;
                            held+=EmitAt(pos,RoadCover.Asphalt,14,true);
                        }
                        if(brief!=0 || held<15)throw new InvalidOperationException($"Low-speed smoke at {fps} fps, direction {direction}: brief {brief}, sustained {held}.");
                        report.Add($"Low-speed {direction} at {fps} fps: brief scrub {brief}, sustained wheelspin {held}.");
                    }
                    frame.resetGeneration++;
                    int count=EmitAt(120,RoadCover.Asphalt,14,true);
                    for(int i=0;i<count;i++)if(particles[i].position.z<119.9f)throw new InvalidOperationException("Plume crossed a reset.");
                    UnityEngine.Object.Destroy(car.gameObject);
                }
            }finally{SceneManager.UnloadSceneAsync(scene);}
            return string.Join("\n",report);
        }
        public static string CheckImportedMaterials(){
            var report=new List<string>();
            foreach(var setup in new[]{
                ("SHIBATA31","SHIBATA31.Detail","OkuibukiVisual","OkuibukiCar"),
                ("Lynk155","Lynk155","Zhuzhou155Visual","Zhuzhou155Car")}){
                string folder="Assets/_Project/Vehicles/"+setup.Item1+"/";
                var fbx=AssetDatabase.LoadAssetAtPath<GameObject>(folder+setup.Item2+".fbx");
                var imported=fbx.GetComponentsInChildren<MeshRenderer>(true).GroupBy(r=>r.GetComponent<MeshFilter>().sharedMesh)
                    .ToDictionary(g=>g.Key,g=>g.First().sharedMaterials);
                foreach(var name in new[]{setup.Item3,setup.Item4}){
                    var saved=AssetDatabase.LoadAssetAtPath<GameObject>(folder+name+".prefab");
                    int count=0,slots=0;
                    foreach(var renderer in saved.GetComponentsInChildren<MeshRenderer>(true)){
                        var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                        if(!mesh || !imported.TryGetValue(mesh,out var expected))continue;
                        if(mesh.subMeshCount!=expected.Length || !renderer.sharedMaterials.SequenceEqual(expected))
                            throw new InvalidOperationException($"FBX material mismatch on {name}/{renderer.name}");
                        for(int i=0;i<mesh.subMeshCount;i++)
                            if(mesh.GetIndexCount(i)==0)throw new InvalidOperationException("Empty submesh on "+mesh.name);
                        count++;
                        slots+=expected.Length;
                    }
                    if(count==0)throw new InvalidOperationException("No FBX renderers found on "+name);
                    report.Add($"{name}: {count} imported renderers, {slots} occupied slots match FBX");
                }
            }
            return string.Join("\n",report);
        }
        public static string CheckRearLamps(){
            if(!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode.");
            var report=new System.Text.StringBuilder();
            var scene=SceneManager.CreateScene("Lamp bench "+Guid.NewGuid(),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            try{
                foreach(var path in new[]{"SHIBATA31/OkuibukiCar","Lynk155/Zhuzhou155Car"}){
                    var prefab=AssetDatabase.LoadAssetAtPath<RaceCar>("Assets/_Project/Vehicles/"+path+".prefab");
                    var car=UnityEngine.Object.Instantiate(prefab);
                    SceneManager.MoveGameObjectToScene(car.gameObject,scene);
                    var lamp=car.GetComponentsInChildren<RearLamp>().Single();
                    var renderer=lamp.GetComponent<MeshRenderer>();
                    var material=renderer.sharedMaterials[lamp.materialIndex];
                    if(!material.IsKeywordEnabled("_EMISSION") || material.GetColor("_EmissionColor")!=RearLamp.RunningEmission)
                        throw new InvalidOperationException("Missing running-light emission on "+material.name);
                    var update=(Action)Delegate.CreateDelegate(typeof(Action),lamp,"LateUpdate");
                    var block=new MaterialPropertyBlock();
                    float Red(){
                        update();
                        renderer.GetPropertyBlock(block,lamp.materialIndex);
                        return block.isEmpty?material.GetColor("_EmissionColor").r:block.GetColor("_EmissionColor").r;
                    }
                    float idle=Red();
                    var driver=new Input();car.Driver=driver;car.EnabledDrive=true;
                    var tick=(Action)Delegate.CreateDelegate(typeof(Action),car,"FixedUpdate");
                    var capture=(Func<RaceCar,NetCarFrame>)Delegate.CreateDelegate(typeof(Func<RaceCar,NetCarFrame>),
                        typeof(OnlineRace).GetMethod("Capture",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic));
                    var samples=new List<(string label,float red,NetCarFrame frame)>();
                    void Sample(string label,bool lit){
                        float red=Red();
                        if(lit ? red<idle*3 : !Mathf.Approximately(red,idle))
                            throw new InvalidOperationException($"Unexpected {label} lamp on {path}: {red:F2}");
                        var sent=capture(car);
                        var received=JsonUtility.FromJson<NetCarFrame>(JsonUtility.ToJson(sent));
                        samples.Add((label,red,received));
                    }
                    void Drive(float brake,float hand){
                        driver.command=new DriveCommand{brake=brake,hand=hand,throttle=brake==0?.5f:0};
                        for(int i=0;i<12;i++)tick();
                    }
                    Sample("running",false);
                    Drive(0,1);Sample("lever",true);
                    // Exercise the two independent signals, including a held lever with no rear pressure.
                    car.CompetitionChassis.Step(car.AppliedCommand,0,.02f);
                    if(car.CompetitionChassis.HandBar!=0)throw new InvalidOperationException("Rear pressure did not release.");
                    Sample("lever held at 0 bar",true);
                    Drive(1,1);Sample("both",true);Drive(1,0);Sample("release lever",true);
                    Drive(0,0);Sample("released",false);Drive(1,0);Sample("foot",true);
                    Drive(1,1);Drive(0,1);Sample("release pedal",true);Drive(0,0);Sample("released again",false);
                    car.MakeReplica();
                    foreach(var sample in samples){
                        car.ShowReplica(sample.frame,sample.frame,1,0);
                        if(!Mathf.Approximately(Red(),sample.red))
                            throw new InvalidOperationException($"Replica lamp disagreed with {path} at {sample.label}.");
                    }
                    for(int i=0;i<renderer.sharedMaterials.Length;i++){
                        if(i==lamp.materialIndex)continue;
                        renderer.GetPropertyBlock(block,i);
                        if(!block.isEmpty)throw new InvalidOperationException("Another submesh was overridden on "+path);
                    }
                    report.AppendLine($"{material.name}[{lamp.materialIndex}] local/replica "+
                        string.Join(", ",samples.Select(s=>$"{s.label} {s.red:F2}")));
                }
            }finally{SceneManager.UnloadSceneAsync(scene);}
            return report.ToString();
        }
        public static string Run(){
            if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode.");
            var scene=SceneManager.CreateScene("31 visual bench "+Guid.NewGuid(),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            try{
                var sim=scene.GetPhysicsScene();
                var road=new GameObject("Dry skid pad");SceneManager.MoveGameObjectToScene(road,scene);
                road.transform.position=Vector3.down*.5f;
                road.AddComponent<BoxCollider>().size=new Vector3(800,1,800);
                var prefab=AssetDatabase.LoadAssetAtPath<RaceCar>("Assets/_Project/Vehicles/SHIBATA31/OkuibukiCar.prefab");
                var car=UnityEngine.Object.Instantiate(prefab,Vector3.up*.35f,Quaternion.identity);
                SceneManager.MoveGameObjectToScene(car.gameObject,scene);
                var fx=car.GetComponent<TyreSlipPlume>();
                ((Action)Delegate.CreateDelegate(typeof(Action),fx,"Start"))();
                var input=new Input();car.Driver=input;
                var rig=car.GetComponent<SuspensionVisualRig>();
                var fxStep=(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),fx,"EmitContacts");
                var drive=(Action)Delegate.CreateDelegate(typeof(Action),car,"FixedUpdate");
                var wheels=(Action)Delegate.CreateDelegate(typeof(Action),car,"LateUpdate");
                var links=(Action)Delegate.CreateDelegate(typeof(Action),rig,"LateUpdate");
                var smoke=car.GetComponentInChildren<ParticleSystem>();
                var emitted=new int[car.wheels.Length];
                var particles=new ParticleSystem.Particle[smoke.main.maxParticles];
                int peak=0;float error=0,compression=0,steer=0;
                float dt=Time.fixedDeltaTime;
                void Step(){
                    drive();sim.Simulate(dt);wheels();links();fxStep(dt);
                    int count=smoke.GetParticles(particles);
                    for(int i=0;i<car.wheels.Length;i++){
                        if(!car.TyreContact(i,out _,out var point,out _,out _))continue;
                        for(int j=0;j<count;j++){
                            var p=particles[j];
                            if(Mathf.Abs(p.remainingLifetime-p.startLifetime)<.0001f &&
                                (p.position-point).sqrMagnitude<.2f*.2f)emitted[i]++;
                        }
                    }
                    smoke.Simulate(dt,false,false,false);
                    peak=Mathf.Max(peak,smoke.particleCount);
                    steer=Mathf.Max(steer,Mathf.Abs(car.wheels[0].steerAngle));
                    foreach(var j in rig.joints){
                        if(j.attachment!=SuspensionVisualRig.Attachment.Stretch)continue;
                        var end=j.pivot.TransformPoint(Vector3.forward*j.bindLength);
                        var hub=j.carrier.position+car.transform.TransformVector(j.wheelOffset);
                        error=Mathf.Max(error,Vector3.Distance(end,hub));
                        compression=Mathf.Max(compression,Mathf.Abs(j.pivot.localScale.z-1)*j.bindLength);
                    }
                }
                for(int i=0;i<75;i++)Step();
                int idle=smoke.particleCount;car.EnabledDrive=true;input.command=new DriveCommand{throttle=1};
                for(int i=0;i<168;i++)Step();
                input.command=new DriveCommand{steer=.70f,hand=1,throttle=1};
                for(int i=0;i<36;i++)Step();
                input.command=new DriveCommand{steer=-.68f,throttle=.8f};
                for(int i=0;i<45;i++)Step();
                bool rubber=car.tires.All(t=>t.GetComponentsInChildren<MeshFilter>().Count(f=>f.name.StartsWith("Tyre_") && f.sharedMesh.isReadable)==1);
                string perWheel=string.Join("/",emitted);
                if(rig.joints.Length!=28 || !rubber || idle!=0 || emitted.Any(n=>n==0) || steer<1 || error>.001f || compression<.001f)
                    throw new InvalidOperationException($"rig {rig.joints.Length}, tyre {rubber}, idle {idle}, particles FL/FR/RL/RR {perWheel}, error {error}, travel {compression}, steer {steer}");
                return $"28 visual joints, 4 deformable tyres; rest plume {idle}, peak particles {peak}, emitted FL/FR/RL/RR {perWheel}; peak |FL steer| {steer:F2} deg, max change in joint length {compression*1000:F1} mm; stretching joint endpoint error {error*1000:F3} mm.";
            }finally{SceneManager.UnloadSceneAsync(scene);}
        }
    }
}

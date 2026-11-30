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
                    car.CompetitionChassis.Step(new DriveCommand{brake=1},0,.02f);
                    float braking=Red();
                    car.CompetitionChassis.ResetControls();
                    car.CompetitionChassis.Step(default,1,.02f);
                    float hand=Red();
                    car.MakeReplica();
                    var frame=new NetCarFrame{rotation=Quaternion.identity,tyres=Enumerable.Repeat(Quaternion.identity,4).ToArray(),brakeLights=true};
                    car.ShowReplica(frame,frame,1,0);
                    float remote=Red();
                    frame.brakeLights=false;
                    car.ShowReplica(frame,frame,1,0);
                    float released=Red();
                    if(braking<idle*3 || !Mathf.Approximately(remote,braking) || !Mathf.Approximately(idle,hand) ||
                        !Mathf.Approximately(idle,released)) throw new InvalidOperationException("Brake state mismatch on "+path);
                    for(int i=0;i<renderer.sharedMaterials.Length;i++){
                        if(i==lamp.materialIndex)continue;
                        renderer.GetPropertyBlock(block,i);
                        if(!block.isEmpty)throw new InvalidOperationException("Another submesh was overridden on "+path);
                    }
                    report.AppendLine($"{material.name}[{lamp.materialIndex}] running {idle:F2}, foot {braking:F2}, hand {hand:F2}, replica {remote:F2}, released {released:F2}");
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
                var fxStep=(Action)Delegate.CreateDelegate(typeof(Action),fx,"LateUpdate");
                var drive=(Action)Delegate.CreateDelegate(typeof(Action),car,"FixedUpdate");
                var wheels=(Action)Delegate.CreateDelegate(typeof(Action),car,"LateUpdate");
                var links=(Action)Delegate.CreateDelegate(typeof(Action),rig,"LateUpdate");
                var smoke=car.GetComponentInChildren<ParticleSystem>();
                var emitted=new int[car.wheels.Length];
                var particles=new ParticleSystem.Particle[smoke.main.maxParticles];
                int peak=0;float error=0,compression=0,steer=0;
                float dt=Time.fixedDeltaTime;
                void Step(){
                    drive();sim.Simulate(dt);wheels();links();fxStep();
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

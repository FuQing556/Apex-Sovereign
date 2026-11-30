using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Apex.Editor {
public static class ParkingManoeuvreCheck {
    const float Dt=.02f;
    static string Measurement(float sample)=>float.IsNaN(sample)?"—":sample.ToString("F2",CultureInfo.InvariantCulture);

    [MenuItem("Apex/Checks/Vehicles/Compare parking starts and reversals in Play Mode")]
    static void Menu()=>Debug.Log(Run());

    public static string Run(){
        if(!Application.isPlaying)throw new InvalidOperationException("Run in Play Mode.");
        var report=new StringBuilder();
        var args=Environment.GetCommandLineArgs();
        int traceArg=Array.IndexOf(args,"-manoeuvreTrace");
        using var trace=traceArg>=0 ? new StreamWriter(args[traceArg+1]) : null;
        trace?.WriteLine("car,phase,t_s,signed_kmh,speed_kmh,R,gas,brake,front_bar,rear_bar,shaft_nm,engine_rpm,clutch,yaw_deg_s,body_lateral_mps,FL_scrub,FR_scrub,RL_scrub,RR_scrub,FL_rpm,FR_rpm,RL_rpm,RR_rpm,live_particles");
        var scene=SceneManager.CreateScene("Parking starts "+Guid.NewGuid(),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        try{
            var physics=scene.GetPhysicsScene();
            var road=new GameObject("Level roadside asphalt");SceneManager.MoveGameObjectToScene(road,scene);
            road.transform.position=Vector3.down*.5f;
            road.AddComponent<BoxCollider>().size=new Vector3(1400,1,1400);
            var surface=road.AddComponent<TyreSurface>();surface.cover=RoadCover.Asphalt;
            surface.settings=AssetDatabase.LoadAssetAtPath<RoadsideSettings>("Assets/_Project/Tracks/Roadside.asset");
            foreach(string path in new[]{"Assets/_Project/Vehicles/SHIBATA31/OkuibukiCar.prefab",ZhuzhouCarBuilder.CarPath}){
                var prefab=AssetDatabase.LoadAssetAtPath<RaceCar>(path);
                for(int run=0;run<3;run++){
                    var car=Object.Instantiate(prefab,Vector3.up*.35f,Quaternion.identity,new InstantiateParameters{scene=scene});
                    try{
                        car.Chassis.interpolation=RigidbodyInterpolation.None;
                        var driver=new LocalDriver(car);car.Driver=driver;
                        var capture=(Action<DriverInputFrame>)Delegate.CreateDelegate(typeof(Action<DriverInputFrame>),driver,"CaptureDemonstrationKeyboard");
                        var tick=(Action)Delegate.CreateDelegate(typeof(Action),car,"FixedUpdate");
                        var fx=car.GetComponent<TyreSlipPlume>();
                        ((Action)Delegate.CreateDelegate(typeof(Action),fx,"Start"))();
                        var emit=(Action<float>)Delegate.CreateDelegate(typeof(Action<float>),fx,"EmitContacts");
                        var smoke=fx.GetComponentInChildren<ParticleSystem>();
                        for(int i=0;i<80;i++){tick();physics.Simulate(Dt);}
                        car.EnabledDrive=true;
                        void Stage(string label,int ticks,DriverInputFrame keys){
                            float firstDir=float.NaN,first5=float.NaN,front=0,rear=0,maxBar=0;
                            float speed1=float.NaN,speed2=float.NaN,angle=0;
                            int changes=0,peakSmoke=0,driven=car.spec.frontWheelDrive?0:2;
                            bool last=car.Reversing;
                            for(int i=0;i<ticks;i++){
                                float speedBeforeInput=car.Speed;
                                capture(keys);tick();physics.Simulate(Dt);car.SampleWheelPresentation();
                                emit(Dt);smoke.Simulate(Dt,false,false,false);
                                float t=(i+1)*Dt,kmh=car.ForwardSpeed*3.6f;
                                if(i==49)speed1=kmh;
                                if(i==99)speed2=kmh;
                                if(last!=car.Reversing){
                                    if((!keys.forward && !keys.back) || speedBeforeInput>car.spec.directionThreshold+.005f)
                                        throw new InvalidOperationException($"{car.spec.name} changed direction in {label} at {speedBeforeInput:F2} m/s, tick {i}.");
                                    last=car.Reversing;changes++;
                                }
                                if(float.IsNaN(firstDir) && car.AppliedCommand.throttle>0 && car.Reversing==keys.back)firstDir=t;
                                if(float.IsNaN(first5) && (keys.forward || keys.back) && (keys.back?-kmh:kmh)>=5)first5=t;
                                float shaft=car.wheels[driven].motorTorque+car.wheels[driven+1].motorTorque;
                                var w=car.WheelSamples;
                                if(car.GroundedCount!=4 || !float.IsFinite(kmh))throw new InvalidOperationException(car.spec.name+" unexpected contact or speed in "+label);
                                front=Mathf.Max(front,Mathf.Max(w[0].slip,w[1].slip));
                                rear=Mathf.Max(rear,Mathf.Max(w[2].slip,w[3].slip));
                                maxBar=Mathf.Max(maxBar,car.CompetitionChassis.FrontBar);
                                angle=Mathf.Max(angle,Mathf.Abs(car.Chassis.angularVelocity.y*Mathf.Rad2Deg));
                                peakSmoke=Mathf.Max(peakSmoke,smoke.particleCount);
                                if(trace!=null)trace.WriteLine(FormattableString.Invariant($"{car.spec.name},{label},{t:F2},{kmh:F3},{car.Speed*3.6f:F3},{(car.Reversing?1:0)},{car.AppliedCommand.throttle:F3},{car.AppliedCommand.brake:F3},{car.CompetitionChassis.FrontBar:F2},{car.CompetitionChassis.RearBar:F2},{shaft:F1},{car.EngineRpm:F0},{car.Driveline.Engagement:F3},{car.Chassis.angularVelocity.y*Mathf.Rad2Deg:F2},{Vector3.Dot(car.Chassis.linearVelocity,car.transform.right):F3},{w[0].slip:F3},{w[1].slip:F3},{w[2].slip:F3},{w[3].slip:F3},{car.wheels[0].rpm:F1},{car.wheels[1].rpm:F1},{car.wheels[2].rpm:F1},{car.wheels[3].rpm:F1},{smoke.particleCount}"));
                            }
                            if(label=="standing-S"){
                                // The two cars deliberately have different parking responses with a full digital pedal.
                                bool speedInRange=path==ZhuzhouCarBuilder.CarPath ? speed2< -23 && speed2> -35 : speed2< -9 && speed2> -18;
                                if(!speedInRange || !car.Reversing)throw new InvalidOperationException($"{car.spec.name} standing reverse reached {speed2:F2} km/h at two seconds.");
                            }
                            if(label=="reverse-speed-hold" && (car.ForwardSpeed< -car.spec.reverseLimit-.5f || car.ForwardSpeed> -car.spec.reverseLimit*.80f))
                                throw new InvalidOperationException($"{car.spec.name} sustained reverse reached {car.ForwardSpeed:F2} m/s for a limit of {car.spec.reverseLimit:F2} m/s.");
                            report.AppendLine(FormattableString.Invariant($"{car.spec.name} {label}: 1s/2s/end={Measurement(speed1)}/{Measurement(speed2)}/{car.ForwardSpeed*3.6f:F2} km/h; requested drive at {Measurement(firstDir)}s, 5 km/h at {Measurement(first5)}s, direction changes={changes}, peak front/rear scrub={front:F2}/{rear:F2} m/s, max front brake={maxBar:F1} bar, peak yaw={angle:F2} deg/s, smoke={peakSmoke}"));
                        }
                        var gas=new DriverInputFrame{forward=true};var back=new DriverInputFrame{back=true};
                        if(run==2){
                            Stage("parking-S-tap",6,back);
                            Stage("parking-tap-release",12,default);
                            Stage("parking-S-right",45,new DriverInputFrame{back=true,right=true});
                            Stage("parking-roll",15,default);
                            Stage("parking-S-left",30,new DriverInputFrame{back=true,left=true});
                            Stage("parking-stop-W",45,gas);
                        }else if(run==1){
                            Stage("standing-S",175,back);
                            Stage("release-S",24,default);
                            Stage("reverse-again",70,back);
                            Stage("reverse-speed-hold",300,back);
                            Stage("reverse-to-W",150,gas);
                        }else{
                            Stage("standing-W",125,gas);
                            Stage("W-to-held-S",275,back);
                            Stage("reverse-turn",80,new DriverInputFrame{back=true,right=true});
                        }
                    }finally{Object.DestroyImmediate(car.gameObject);}
                }
            }
            return report.ToString();
        }finally{SceneManager.UnloadSceneAsync(scene);}
    }
}
}

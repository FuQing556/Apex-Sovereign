using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
public static class StraightLineCheck {
    sealed class FullThrottle : IDriver {
        public DriveCommand command=new DriveCommand{throttle=1};
        public DriveCommand Read()=>command;
    }
    [MenuItem("Apex/Verify Okuibuki acceleration and braking in Play Mode")]
    static void CheckOkuibukiMenu()=>Debug.Log(Run());
    [MenuItem("Apex/Verify Zhuzhou acceleration and braking in Play Mode")]
    static void CheckZhuzhouMenu()=>Debug.Log(Run(ZhuzhouCarBuilder.CarPath));
    public static string Run()=>Run("Assets/_Project/Vehicles/SHIBATA31/OkuibukiCar.prefab");
    [MenuItem("Apex/Checks/Vehicles/Measure tyre feedback around upshifts and wheel lock")]
    static void TyreFeedbackMenu()=>Debug.Log(RunTyreFeedback());

    struct PeakFeedback {
        public float rawSlip,scrubSpeed,deposit,squeal,brakeBar,brakePedal;
        public void Include(PeakFeedback sample){
            rawSlip=Mathf.Max(rawSlip,sample.rawSlip);scrubSpeed=Mathf.Max(scrubSpeed,sample.scrubSpeed);
            deposit=Mathf.Max(deposit,sample.deposit);squeal=Mathf.Max(squeal,sample.squeal);
            brakeBar=Mathf.Max(brakeBar,sample.brakeBar);brakePedal=Mathf.Max(brakePedal,sample.brakePedal);
        }
        public void Measure(RaceCar car,TyreMarkField marks,DrivingSounds sounds){
            brakeBar=Mathf.Max(brakeBar,car.CompetitionChassis.FrontBar);
            brakePedal=Mathf.Max(brakePedal,car.AppliedCommand.brake);
            float squaredSqueal=0;
            for(int i=0;i<car.wheels.Length;i++){
                var w=car.wheels[i];
                if(!w.GetGroundHit(out var hit) || hit.force<=0)continue;
                var speed=car.Chassis.GetPointVelocity(hit.point);
                float longitudinal=Vector3.Dot(speed,hit.forwardDir)-w.rpm*w.radius*(2*Mathf.PI/60);
                float lateral=Vector3.Dot(speed,hit.sidewaysDir);
                rawSlip=Mathf.Max(rawSlip,Mathf.Sqrt(longitudinal*longitudinal+lateral*lateral));
                float scrub=RaceCar.TyreScrubSpeed(w,hit,speed);
                scrubSpeed=Mathf.Max(scrubSpeed,scrub);
                deposit=Mathf.Max(deposit,marks.DepositFraction(scrub));
                float channel=sounds.ScrubFraction(car.WheelCover(i),scrub);
                squaredSqueal+=channel*channel;
            }
            squeal=Mathf.Max(squeal,Mathf.Sqrt(squaredSqueal/car.wheels.Length));
        }
        public override string ToString()=>FormattableString.Invariant($"rawSlip={rawSlip:F2}, scrub={scrubSpeed:F2} m/s, mark={deposit:F3}, squeal={squeal:F3}, brake={brakePedal:F2}, frontBar={brakeBar:F1}");
    }
    public static string RunTyreFeedback()=>RunTyreFeedback(null);
    [MenuItem("Apex/Checks/Vehicles/Trace third to fourth gear in Play Mode")]
    static void ShiftTraceMenu()=>Debug.Log(RunShiftTrace());
    public static string RunShiftTrace(){
        var trace=new System.Text.StringBuilder("car,throttle,shift_s,speed_kmh,engine_rpm,shaft_rpm,combustion_pedal,clutch_engagement,axle_nm,front_bar,rear_bar,hand_bar\n");
        RunTyreFeedback(trace);
        return trace.ToString();
    }
    readonly struct ShiftSample {
        readonly float speed,rpm,shaft,firing,clutch,torque,frontBar,rearBar,handBar;
        public ShiftSample(RaceCar car){
            int first=car.spec.frontWheelDrive?0:2;
            torque=car.wheels[first].motorTorque+car.wheels[first+1].motorTorque;
            var d=car.Driveline;var c=car.CompetitionChassis;
            speed=car.Speed*3.6f;rpm=d.EngineRpm;shaft=d.ShaftRpm;firing=d.FiringThrottle;clutch=d.Engagement;
            frontBar=c.FrontBar;rearBar=c.RearBar;handBar=c.HandBar;
        }
        public void Write(System.Text.StringBuilder trace,string name,float throttle,float time){
            trace.AppendLine(FormattableString.Invariant($"{name},{throttle:F2},{time:F2},{speed:F4},{rpm:F2},{shaft:F2},{firing:F4},{clutch:F4},{torque:F2},{frontBar:F2},{rearBar:F2},{handBar:F2}"));
        }
    }
    static string RunTyreFeedback(System.Text.StringBuilder trace){
        if(!Application.isPlaying)throw new InvalidOperationException("Run in Play Mode.");
        var report=new System.Text.StringBuilder();
        var marks=AssetDatabase.LoadAssetAtPath<TyreMarkField>("Assets/_Project/Race/TyreMarks.prefab");
        var sounds=AssetDatabase.LoadAssetAtPath<DrivingSounds>("Assets/_Project/Audio/DrivingSounds.asset");
        var roadside=AssetDatabase.LoadAssetAtPath<RoadsideSettings>("Assets/_Project/Tracks/Roadside.asset");
        var scene=SceneManager.CreateScene("Shift tyre feedback "+Guid.NewGuid(),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        try{
            var physics=scene.GetPhysicsScene();
            var road=new GameObject("Straight traction test surface");
            SceneManager.MoveGameObjectToScene(road,scene);
            road.transform.position=Vector3.down*.5f;
            road.AddComponent<BoxCollider>().size=new Vector3(300,1,8000);
            var surface=road.AddComponent<TyreSurface>();
            surface.settings=roadside;
            foreach(var path in new[]{"Assets/_Project/Vehicles/SHIBATA31/OkuibukiCar.prefab",ZhuzhouCarBuilder.CarPath}){
                var prefab=AssetDatabase.LoadAssetAtPath<RaceCar>(path);
                var cases=new[]{(RoadCover.Asphalt,1f),(RoadCover.Kerb,1f),(RoadCover.Grass,1f),(RoadCover.Asphalt,.5f)};
                foreach(var (brakingSurface,throttle) in cases){
                    if(trace!=null && brakingSurface!=RoadCover.Asphalt)continue;
                    surface.cover=RoadCover.Asphalt;
                    var car=UnityEngine.Object.Instantiate(prefab,new Vector3(0,.35f,0),Quaternion.identity,new InstantiateParameters{scene=scene});
                    car.Chassis.interpolation=RigidbodyInterpolation.None;
                    var driver=new FullThrottle();driver.command.throttle=throttle;car.Driver=driver;
                    var tick=(Action)Delegate.CreateDelegate(typeof(Action),car,"FixedUpdate");
                    void Step(){tick();physics.Simulate(.02f);}
                    for(int i=0;i<60;i++)Step();
                    car.EnabledDrive=true;
                    int observed=0,window=0,historyIndex=0;
                    var history=new PeakFeedback[10];
                    PeakFeedback peak=default,before=default;
                    float peakTime=0,shiftStart=0,firstFiring=0,fullFiring=0,sixty=0,hundred=0;
                    for(int i=0;i<3000;i++){
                        int from=car.Gear;
                        // Keep the last third-gear state before the shift request, including gear torque.
                        ShiftSample preShift=trace!=null && from==2?new ShiftSample(car):default;
                        Step();
                        if(trace!=null && from==2 && car.Gear==3)preShift.Write(trace,car.spec.name,throttle,0);
                        float seconds=(i+1)*.02f;
                        float kph=car.ForwardSpeed*3.6f;
                        if(sixty==0 && kph>=60)sixty=seconds;
                        if(hundred==0 && kph>=100)hundred=seconds;
                        if(car.Gear>from){
                            observed++;window=trace!=null && car.Gear==3?60:40;peak=before=default;peakTime=0;
                            shiftStart=seconds-.02f;firstFiring=fullFiring=0;
                            foreach(var v in history)before.Include(v);
                        }
                        PeakFeedback sample=default;sample.Measure(car,marks,sounds);
                        history[historyIndex]=sample;historyIndex=(historyIndex+1)%history.Length;
                        if(window<=0)continue;
                        int windowLength=trace!=null && car.Gear==3?60:40;
                        float sinceShift=(windowLength+1-window)*.02f;
                        if(trace!=null && car.Gear==3)new ShiftSample(car).Write(trace,car.spec.name,throttle,sinceShift);
                        if(firstFiring==0 && car.Driveline.FiringThrottle>0)firstFiring=sinceShift;
                        if(fullFiring==0 && car.Driveline.FiringThrottle>=throttle-.0001f)fullFiring=sinceShift;
                        if(sample.scrubSpeed>peak.scrubSpeed)peakTime=sinceShift;
                        peak.Include(sample);
                        if(--window!=0)continue;
                        if(peak.brakePedal>0 || peak.brakeBar>1)
                            throw new InvalidOperationException("Unexpected braking on straight upshift: "+peak);
                        // Both production cars resume firing during clutch take-up on this straight.
                        if(trace==null && car.Gear==3 && (firstFiring<=0 || firstFiring>.221f || fullFiring<=0 || fullFiring>.421f))
                            throw new InvalidOperationException($"Delayed third-to-fourth combustion on {car.spec.name} at {throttle} throttle: {firstFiring:F2}/{fullFiring:F2}s.");
                        if((throttle<=.5f || car.spec.frontWheelDrive) && (peak.deposit>.08f || peak.squeal>.05f))
                            throw new InvalidOperationException("Scrub during a clean straight upshift on "+car.spec.name+": "+peak);
                        if(brakingSurface==RoadCover.Asphalt)
                            report.AppendLine(FormattableString.Invariant($"{car.spec.name} throttle={throttle:F2} {car.Gear}→{car.Gear+1} at {shiftStart:F2}s before[-.20,0]: {before}; after[0,{windowLength*.02f:F2}]: {peak}; scrubPeakAt={peakTime:F2}s; first/full firing={firstFiring:F2}/{fullFiring:F2}s (0=outside window)"));
                        if(observed>=3)break;
                    }
                    if(observed<3)throw new InvalidOperationException("Did not see three upshifts on "+car.spec.name);
                    if(brakingSurface==RoadCover.Asphalt)report.AppendLine(FormattableString.Invariant(
                        $"{car.spec.name} throttle={throttle:F2} 0-60={sixty:F2}s 0-100={hundred:F2}s"));
                    // Sample a real loaded lock. On the grass the contact still leaves
                    // a visible track, but the verge loop owns its sound.
                    surface.cover=brakingSurface;
                    driver.command=new DriveCommand{brake=1,hand=1,clutch=1};
                    peak=default;
                    for(int i=0;i<50;i++){Step();peak.Measure(car,marks,sounds);}
                    report.AppendLine($"{car.spec.name} {brakingSurface} lock: {peak}");
                    if(peak.brakeBar<10 || peak.deposit<.5f || (brakingSurface==RoadCover.Grass?peak.squeal>.01f:peak.squeal<.25f))
                        throw new InvalidOperationException("Wheel lock feedback regression: "+report);
                    UnityEngine.Object.DestroyImmediate(car.gameObject);
                }
            }
            return report.ToString();
        }finally{SceneManager.UnloadSceneAsync(scene);}
    }
    public static string Run(string prefabPath){
        if(!Application.isPlaying)throw new InvalidOperationException("Run in Play Mode.");
        var scene=SceneManager.CreateScene("Straight line check "+Guid.NewGuid(),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        try {
            var physics=scene.GetPhysicsScene();
            var floor=new GameObject("Test road");SceneManager.MoveGameObjectToScene(floor,scene);
            floor.transform.position=new Vector3(0,-.5f,3500);
            floor.AddComponent<BoxCollider>().size=new Vector3(100,1,8000);
            var prefab=AssetDatabase.LoadAssetAtPath<RaceCar>(prefabPath);
            // Awake configures wheel substeps for the physics scene in which the vehicle is born.
            var car=UnityEngine.Object.Instantiate(prefab,new Vector3(0,.35f,0),Quaternion.identity,new InstantiateParameters{scene=scene});
            var driver=new FullThrottle();car.Driver=driver;
            int driven=car.spec.frontWheelDrive?0:2,passive=2-driven;
            var advance=(Action)Delegate.CreateDelegate(typeof(Action),car,"FixedUpdate");
            float dt=Time.fixedDeltaTime,sixty=0;
            for(int i=0;i<60;i++){advance();physics.Simulate(dt);}
            float firstShiftKph=0;
            car.EnabledDrive=true;
            for(int i=1;i<=Mathf.RoundToInt(60/dt);i++){
                advance();physics.Simulate(dt);
                if(car.wheels[passive].motorTorque!=0 || car.wheels[passive+1].motorTorque!=0)
                    throw new InvalidOperationException("Motor torque applied to the free axle.");
                float kph=car.Speed*3.6f;
                if(car.Gear>0 && firstShiftKph==0){
                    firstShiftKph=kph;
                    float firstGearLimit=car.spec.upshift*2*Mathf.PI*car.wheels[driven].radius*3.6f/(60*car.spec.gears[0]*car.spec.finalDrive);
                    if(kph<firstGearLimit-1)throw new InvalidOperationException("Upshift during wheelspin at "+kph+" km/h.");
                }
                if(sixty==0 && kph>=60)sixty=i*dt;
                if(car.ForwardSpeed*3.6f>=100){
                    float brakeStart=car.Chassis.position.z, initialKph=car.ForwardSpeed*3.6f;
                    if(firstShiftKph==0 && car.spec.upshift*2*Mathf.PI*car.wheels[driven].radius/(60*car.spec.gears[0]*car.spec.finalDrive)<car.ForwardSpeed)
                        throw new InvalidOperationException("First gear held above its scheduled shift speed.");
                    for(int j=1;j*dt<20;j++){
                        driver.command=DriveCommand.Pedals(0,1,car.ForwardSpeed,car.spec.directionThreshold);
                        advance();physics.Simulate(dt);
                        if(car.ForwardSpeed<=car.spec.directionThreshold)
                            return $"0-60 {sixty:F2}s, 0-100 {i*dt:F2}s, first upshift {firstShiftKph:F1} km/h; braking {initialKph:F2} to {car.ForwardSpeed*3.6f:F2} km/h in {j*dt:F2}s / {car.Chassis.position.z-brakeStart:F2}m";
                    }
                    throw new InvalidOperationException("Braking did not reach the reverse threshold.");
                }
            }
            throw new InvalidOperationException("Did not reach 100 km/h in 60 s.");
        }finally{SceneManager.UnloadSceneAsync(scene);}
    }
}
}

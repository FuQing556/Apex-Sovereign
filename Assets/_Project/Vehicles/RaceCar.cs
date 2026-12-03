using UnityEngine;
namespace Apex {
[RequireComponent(typeof(Rigidbody))]
public class RaceCar : MonoBehaviour {
    public CarSpec spec;
    public WorkshopCatalog.Part Differential {get;private set;}
    public WorkshopCatalog.Part RearWheels {get;private set;}
    float DifferentialFraction=>Differential?.transferFraction??1f;
    public void FitParts(WorkshopCatalog.Part differential,WorkshopCatalog.Part rearWheels){
        Differential=differential;RearWheels=rearWheels;
        var mounts=GetComponentInChildren<WorkshopMounts>();
        if(mounts && rearWheels!=null)mounts.Fit(rearWheels);
    }
    public WheelCollider[] wheels;
    public Transform[] tires;
    public Transform[] carriers;
    public IDriver Driver {get;set;}
    public event System.Action<DriveCommand> DrivingStep;
    public bool EnabledDrive {get;set;}
    public Rigidbody Chassis {get;private set;}
    NetCarFrame replicaFrame;
    readonly WheelPresentation[] renderedWheels=new WheelPresentation[4];
    readonly Quaternion[] renderedRotations=new Quaternion[4];
    public bool Replica {get;private set;}
    public bool HasNetworkPose=>replicaFrame!=null;
    public Vector3 VisualVelocity=>Replica?(replicaFrame?.velocity??Vector3.zero):Chassis.linearVelocity;
    public WheelPresentation[] WheelSamples=>renderedWheels;
    public Quaternion[] WheelRotations=>renderedRotations;
    int wheelFrame=-1;
    public float Speed=>replicaFrame!=null?replicaFrame.speed:Chassis.linearVelocity.magnitude;
    public int Gear {get;private set;}
    public bool UseRestrictedGears {get;set;}
    public int ForwardGearCount=>UseRestrictedGears && spec.restrictedGearCount>0
        ? Mathf.Min(spec.restrictedGearCount,spec.gears.Length):spec.gears.Length;
    int DrivenLeft=>spec.frontWheelDrive?0:2;
    float AxleRpm=>(wheels[DrivenLeft].rpm+wheels[DrivenLeft+1].rpm)*.5f;
    public float EngineRpm=>replicaFrame!=null?replicaFrame.rpm:spec.competition?driveline.EngineRpm:
        Mathf.Max(spec.idle,Mathf.Abs(AxleRpm)*spec.finalDrive*spec.gears[Gear]);
    public static float TyreScrubSpeed(WheelCollider wheel,WheelHit hit,Vector3 velocity){
        float spin=wheel.rpm*(2*Mathf.PI/60)*wheel.radius;
        float longitudinal=Vector3.Dot(velocity,hit.forwardDir)-spin;
        float lateral=Vector3.Dot(velocity,hit.sidewaysDir);
        // The contact patch deforms under normal traction. At high road speeds
        // the resulting tread-speed difference alone can look like a locked tyre.
        float peak=Mathf.Max(.001f,wheel.forwardFriction.extremumSlip);
        float traction=Mathf.InverseLerp(.50f*peak,peak,Mathf.Abs(hit.forwardSlip));
        longitudinal*=Mathf.SmoothStep(0,1,traction);
        return Mathf.Sqrt(longitudinal*longitudinal+lateral*lateral);
    }
    readonly DriftReward reward=new DriftReward();
    public float BoostRemaining=>reward.Remaining;
    public float BoostPower=>boost;
    public float DriftAngle {get;private set;}
    public float SignedDriftAngle {get;private set;}
    public float HandbrakeApplied=>hand;
    // A held lever still signals braking when the drift controller releases the rear circuit.
    public bool BrakeLampsOn=>Replica?(replicaFrame?.brakeLights??false):
        AppliedCommand.hand>.025f || (competitionChassis!=null
            ? competitionChassis.FrontBar>1f || competitionChassis.HandBar>1f
            : AppliedCommand.brake>.025f || hand>.025f);
    public bool DriftEngaged=>poweredSlide;
    bool impact;
    readonly CompetitionDriveline driveline=new CompetitionDriveline();
    CompetitionChassis competitionChassis;
    TyreContactVisual[] contactVisuals;
    public bool ManualGears {get;private set;}
    public CompetitionDriveline Driveline=>driveline;
    public CompetitionChassis CompetitionChassis=>competitionChassis;
    public int ResetGeneration {get;private set;}
    float correctionKey,correctionAge,releaseSupport;
    public void ResetDrift(){
        ResetGeneration++;
        reward.Clear();boost=hand=driftAge=gripReduction=0;poweredSlide=false;
        if(competitionChassis!=null){
            Gear=0;pedal=steering=keyboardVelocity=correctionKey=correctionAge=releaseSupport=0;Reversing=impact=ManualGears=false;
            driveline.Reset(spec.idle);competitionChassis.ResetControls();
            foreach(var wheel in wheels){wheel.motorTorque=0;wheel.brakeTorque=0;wheel.steerAngle=0;wheel.rotationSpeed=0;}
        }
    }
    public int VehicleContacts {get;private set;}
    public event System.Action<RaceCar> CarContactImpulse;
    public Vector3 LastCarImpulse {get;private set;}
    public Vector3 LastCarContactPoint {get;private set;}
    public float LastCarClosingSpeed {get;private set;}
    public RaceCar LastCarContact {get;private set;}
    public int CarImpulseSample {get;private set;}
    void ObserveCarContact(Collision hit,RaceCar other){
        if(hit.contactCount==0)return;
        var point=hit.GetContact(0);
        LastCarImpulse=hit.impulse;LastCarContactPoint=point.point;
        LastCarClosingSpeed=Mathf.Abs(Vector3.Dot(hit.relativeVelocity,point.normal));
        LastCarContact=other;CarImpulseSample++;CarContactImpulse?.Invoke(this);
    }
    void OnCollisionEnter(Collision hit){
        impact=true;
        if(hit.rigidbody && hit.rigidbody.TryGetComponent<RaceCar>(out var other)){
            VehicleContacts++;ObserveCarContact(hit,other);
        }
    }
    void OnCollisionStay(Collision hit){
        impact=true;
        if(hit.rigidbody && hit.rigidbody.TryGetComponent<RaceCar>(out var other))ObserveCarContact(hit,other);
    }
    public float ForwardSpeed=>replicaFrame!=null?replicaFrame.forward:Vector3.Dot(Chassis.linearVelocity,transform.forward);
    public void MakeReplica(){
        Replica=true;
        enabled=false;Chassis.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;Chassis.isKinematic=true;
        foreach(var wheel in wheels)wheel.enabled=false;
        replicaPosition=Chassis.position;replicaRotation=Chassis.rotation;
    }
    Vector3 replicaPosition;
    Quaternion replicaRotation;
    bool snapReplica;
    public void MoveReplica(){
        if(!Replica)return;
        if(snapReplica){Chassis.position=replicaPosition;Chassis.rotation=replicaRotation;snapReplica=false;}
        else{Chassis.MovePosition(replicaPosition);Chassis.MoveRotation(replicaRotation);}
    }
    public void ShowReplica(NetCarFrame previous,NetCarFrame f,float blend,float ahead){
        if(previous.resetGeneration!=f.resetGeneration || (f.position-previous.position).sqrMagnitude>400){
            if(blend<1)f=previous;else previous=f;
        }
        replicaFrame=blend<.5f?previous:f;
        Gear=replicaFrame.gear;Reversing=replicaFrame.reverse;ManualGears=replicaFrame.manual;SignedDriftAngle=replicaFrame.beta;
        snapReplica|=ResetGeneration!=replicaFrame.resetGeneration;
        ResetGeneration=replicaFrame.resetGeneration;
        var rot=Quaternion.Slerp(previous.rotation,f.rotation,blend);
        if(ahead>0 && f.angular.sqrMagnitude>.0001f)rot=Quaternion.AngleAxis(f.angular.magnitude*ahead*Mathf.Rad2Deg,f.angular)*rot;
        replicaPosition=Vector3.Lerp(previous.position,f.position,blend)+f.velocity*ahead;replicaRotation=rot;
        snapReplica|=(replicaPosition-Chassis.position).sqrMagnitude>100;
        GroundedCount=0;
        for(int i=0;i<4;i++){
            var spin=Quaternion.Slerp(previous.tyres[i],f.tyres[i],blend);
            if(f.wheels?.Length!=4 || previous.wheels?.Length!=4){
                renderedWheels[i]=default;
                tires[i].rotation=rot*spin;continue;
            }
            var a=previous.wheels[i];var b=f.wheels[i];var sample=blend<.5f?a:b;
            sample.hub=Vector3.Lerp(a.hub,b.hub,blend);sample.steer=Mathf.Lerp(a.steer,b.steer,blend);
            if(a.load>0 && b.load>0){
                sample.depth=Mathf.Lerp(a.depth,b.depth,blend);sample.normal=Vector3.Lerp(a.normal,b.normal,blend).normalized;
                sample.slip=Mathf.Lerp(a.slip,b.slip,blend);sample.load=Mathf.Lerp(a.load,b.load,blend);
            }
            renderedWheels[i]=sample;renderedRotations[i]=spin;
            if(sample.load>0)GroundedCount++;
            PlaceWheel(i);
        }
    }
    public bool Reversing {get;private set;}
    public int GroundedCount {get;private set;}
    readonly Collider[] groundColliders=new Collider[4];
    readonly TyreSurface[] surfaces=new TyreSurface[4];
    readonly RoadCover[] contactCover=new RoadCover[4];
    public RoadCover WheelCover(int i)=>Replica?(renderedWheels[i].load>0?renderedWheels[i].cover:RoadCover.Air):
        !groundColliders[i]?RoadCover.Air:contactCover[i];
    public Vector2 WheelGrip(int i)=>!groundColliders[i]?Vector2.zero:surfaces[i]?surfaces[i].GripFor(contactCover[i]):Vector2.one;
    public DriveCommand AppliedCommand {get;private set;}
    public DriverInputFrame AppliedInput {get;private set;}
    void Update(){if(Driver is LocalDriver local)local.Capture();}
    void OnApplicationFocus(bool focused){if(!focused && Driver is LocalDriver local)local.Release();}
    float steering,keyboardVelocity,hand,boost,pedal;
    float driftAge,gripReduction;
    bool poweredSlide;
    void Awake(){
        Chassis=GetComponent<Rigidbody>(); Chassis.mass=spec.mass;
        Chassis.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        Chassis.centerOfMass=new Vector3(0,spec.centerHeight,(spec.frontWeight-.5f)*spec.wheelbase);
        gameObject.AddComponent<ExhaustFlame>().Bind(this);
        for(int i=0;i<4;i++){
            var w=wheels[i]; w.radius=i>=2 && spec.rearRadius>0?spec.rearRadius:spec.radius; w.mass=spec.wheelMass; w.suspensionDistance=spec.travel;
            if(spec.competition)w.wheelDampingRate=0; // The competition chassis accounts for rolling losses at contact.
            var longitudinal=w.forwardFriction; longitudinal.stiffness=spec.longitudinalGrip; w.forwardFriction=longitudinal;
            var lateral=w.sidewaysFriction;
            lateral.stiffness=spec.lateralGrip;
            lateral.asymptoteValue=lateral.extremumValue*spec.slidingGripFraction;
            w.sidewaysFriction=lateral;
            var spring=w.suspensionSpring; spring.spring=i<2?spec.frontSpring:spec.rearSpring;spring.damper=spec.damper;w.suspensionSpring=spring;
        }
        wheels[0].ConfigureVehicleSubsteps(10,5,3);
        if(spec.competition){
            competitionChassis=new CompetitionChassis(this);driveline.Reset(spec.idle);
            contactVisuals=new TyreContactVisual[tires.Length];
            for(int i=0;i<tires.Length;i++)contactVisuals[i]=new TyreContactVisual(tires[i]);
        }
    }
    void UpdateSteering(DriveCommand command, float along, float roadSpeed, float yawRate, float lockAngle, float dt){
        float target=command.steer;
        var setup=spec.competition;
        if(!command.keyboardRecovery || !command.digitalSteering || target!=correctionKey || command.hand>0){
            correctionKey=0;correctionAge=0;
        }
        if(!setup || !command.digitalSteering){
            keyboardVelocity=0;
            float rate=target*steering<0?spec.countersteerRate:
                Mathf.Abs(target)<Mathf.Abs(steering)?spec.returnRate:spec.steerRate;
            steering=Mathf.MoveTowards(steering,target,rate*dt);
            return;
        }
        float lockDegrees=Mathf.Max(.01f,lockAngle);
        float angle=steering*lockDegrees;
        bool assist=command.keyboardRecovery && command.hand==0 && along>spec.driftMinSpeed && GroundedCount>=3;
        if(!assist){correctionKey=0;correctionAge=0;}
        float beta=SignedDriftAngle;
        releaseSupport=assist?Mathf.Max(0,releaseSupport-dt):0;
        float aligningAngle=Mathf.Clamp(beta*setup.recoveryCounterGain-yawRate*setup.recoveryYawSeconds,
            -lockDegrees,lockDegrees);
        if(target==0){
            keyboardVelocity=0;
            float returnRate=setup.keyboardCenterDegreesPerSecond+Mathf.Abs(angle)/setup.keyboardCenterSeconds;
            float rest=0;
            if(assist){
                float demand=Mathf.InverseLerp(setup.recoveryNeutralSlip,setup.recoveryNeutralSlip+setup.recoveryCounterSlip,Mathf.Abs(beta));
                demand=Mathf.Max(demand,Mathf.Clamp01(releaseSupport/setup.recoveryResponseSeconds));
                rest=aligningAngle*demand;
                returnRate=Mathf.Max(returnRate,Mathf.Abs(rest-angle)/setup.recoveryResponseSeconds);
            }
            steering=Mathf.MoveTowards(angle,rest,returnRate*dt)/lockDegrees;
            return;
        }
        if(assist && (correctionKey==target || (target*beta>setup.recoveryCounterSlip && -target*yawRate>setup.recoveryYawRate))){
            correctionKey=target;correctionAge+=dt;
            releaseSupport=setup.recoveryFollowSeconds;
            // Start additional rack travel continuously from zero, using the ordinary
            // keyboard acceleration. A long deliberate reversal can still reach full lock.
            float held=Mathf.Max(0,correctionAge-setup.recoveryHoldSeconds);
            float accel=Mathf.Lerp(setup.keyboardAcceleration.x,setup.keyboardAcceleration.y,
                Mathf.InverseLerp(setup.keyboardPrecisionKph.x,setup.keyboardPrecisionKph.y,roadSpeed*3.6f));
            float extra=held*(setup.keyboardStartDegreesPerSecond+.5f*held*accel);
            float requested=Mathf.Clamp(aligningAngle+target*extra,-lockDegrees,lockDegrees);
            float movement=(requested-angle)*(1-Mathf.Exp(-dt/setup.recoveryResponseSeconds));
            float maximum=setup.keyboardMaxDegreesPerSecond*dt;
            steering=(angle+Mathf.Clamp(movement,-maximum,maximum))/lockDegrees;
            keyboardVelocity=0;return;
        }
        float speedBlend=Mathf.InverseLerp(setup.keyboardPrecisionKph.x,setup.keyboardPrecisionKph.y,roadSpeed*3.6f);
        float acceleration=Mathf.Lerp(setup.keyboardAcceleration.x,setup.keyboardAcceleration.y,speedBlend);
        float direction=Mathf.Sign(target);
        float incoming=Mathf.Max(setup.keyboardStartDegreesPerSecond,direction*keyboardVelocity);
        float outgoing=Mathf.MoveTowards(incoming,setup.keyboardMaxDegreesPerSecond,acceleration*dt);
        keyboardVelocity=direction*outgoing;
        float normalStep=(incoming+outgoing)*.5f*dt;

        // Fast travel is local to the remaining angle. Only the ordinary key rate carries through centre.
        float catchDegrees=0;
        if(GroundedCount>=3 && along>0){
            float opposingYaw=Mathf.Clamp01(-direction*yawRate/setup.keyboardCatchYawRate);
            float forwardBlend=Mathf.InverseLerp(0,spec.driftMinSpeed,along);
            catchDegrees=Mathf.Clamp(direction*SignedDriftAngle,0,setup.keyboardCatchDegrees)*opposingYaw*forwardBlend;
        }
        float remaining=Mathf.Max(0,catchDegrees-direction*angle);
        float unwindStep=remaining*(1-Mathf.Exp(-dt/setup.keyboardCenterSeconds));
        float maxStep=setup.keyboardMaxDegreesPerSecond*dt;
        steering=Mathf.MoveTowards(angle,target*lockDegrees,Mathf.Min(normalStep+unwindStep,maxStep))/lockDegrees;
    }
    void FixedUpdate(){wheelFrame=-1;StepDrive(Time.fixedDeltaTime);}
    float ReverseThrottle(float request,float axleRpm){
        float radius=wheels[DrivenLeft].radius;
        float treadSpeed=-axleRpm*(2*Mathf.PI/60)*radius;
        // A loaded driven axle can outrun the chassis before stored wheel/crank
        // energy reaches the road. Begin tapering from the faster indication.
        float reverseSpeed=Mathf.Max(-ForwardSpeed,treadSpeed-1);
        float acceleration=Mathf.Max(0,(spec.reverseLimit-reverseSpeed)/Mathf.Max(.05f,spec.reverseApproachSeconds));
        if(spec.reverseManoeuvreAcceleration>0)acceleration=Mathf.Min(acceleration,spec.reverseManoeuvreAcceleration);
        float rpm=Mathf.Max(spec.idle,EngineRpm);
        float engineNm=spec.enginePowerMap?spec.enginePowerMap.TorqueNm(rpm):spec.engineNm.Evaluate(rpm);
        float availableAxleNm=engineNm*spec.gears[0]*spec.finalDrive*spec.efficiency;
        return Mathf.Min(request,spec.mass*radius*acceleration/Mathf.Max(1,availableAxleNm));
    }
    bool ShouldUpshift(float shiftRpm,float referenceWheelRpm,float axleRpm,DriveCommand command){
        if(shiftRpm>spec.upshift)return true;
        // Keep the original launch and drift schedule. On a hooked-up straight, small tyre slip
        // can leave the ground-speed estimate below the shift point after the crank has passed it.
        if(ForwardGearCount<spec.gears.Length || !spec.roadSpeedAutomaticShifts || spec.upshiftWheelOverspeedTolerance<=0 || Gear==0 || !spec.competition ||
            command.throttle<=0 || command.brake>0 || command.hand>0 || command.clutch>0 || driveline.Engagement<.95f ||
            DriftAngle>spec.gripSlipAllowance || driveline.EngineRpm<spec.upshift)return false;
        var left=wheels[DrivenLeft];var right=wheels[DrivenLeft+1];
        float wheelLimit=referenceWheelRpm*(1+spec.upshiftWheelOverspeedTolerance);
        return left.isGrounded && right.isGrounded && Mathf.Max(left.rpm,right.rpm)<=wheelLimit &&
            axleRpm*spec.finalDrive*spec.gears[Gear]>=spec.upshift;
    }
    void StepDrive(float dt){
        var c=EnabledDrive && Driver!=null?Driver.Read():new DriveCommand{brake=1};
        AppliedInput=Driver is LocalDriver local?local.Input:default;
        AppliedCommand=c;
        if(EnabledDrive)DrivingStep?.Invoke(c);
        var setup=spec.competition;
        int left=DrivenLeft;
        float axleRpm=AxleRpm;
        float shiftWheelRpm=Mathf.Abs(axleRpm);
        if(spec.roadSpeedAutomaticShifts){
            float roadSpeed=Vector3.ProjectOnPlane(Chassis.linearVelocity,transform.up).magnitude;
            shiftWheelRpm=roadSpeed*60/(2*Mathf.PI*wheels[left].radius);
        }
        float shiftRpm=shiftWheelRpm*spec.finalDrive*spec.gears[Gear];
        int oldGear=Gear;
        if(setup && c.resumeAutomatic)ManualGears=false;
        bool requestShift=setup && !c.resumeAutomatic && !c.reverse && c.gearChange!=0 && EnabledDrive;
        int topGear=ForwardGearCount-1;
        int requestedGear=requestShift?Mathf.Clamp(Gear+Mathf.Clamp(c.gearChange,-1,1),0,topGear):Gear;
        if(setup && c.reverse)Gear=0;
        else if(requestedGear!=Gear){
            Gear=requestedGear;ManualGears=true;
        }else if(!ManualGears){
            if(Gear<topGear && ShouldUpshift(shiftRpm,shiftWheelRpm,axleRpm,c))Gear++;
            else if(shiftRpm<spec.downshift && Gear>0)Gear--;
        }
        bool reverse=c.reverse;
        bool shifted=oldGear!=Gear || reverse!=Reversing;
        if(reverse!=Reversing || (c.brake>0 && (!setup || c.throttle<=0)))pedal=0;
        Reversing=reverse;
        float requestedPedal=reverse && setup?ReverseThrottle(c.throttle,axleRpm):c.throttle;
        pedal=Mathf.MoveTowards(pedal,requestedPedal,(requestedPedal>pedal?spec.pedalRise:spec.pedalRelease)*dt);
        if(reverse && !setup)pedal*=Mathf.Clamp01((spec.reverseLimit+1+ForwardSpeed));
        GroundedCount=0;
        Vector3 normal=Vector3.zero;
        bool rearContact=false;
        for(int i=0;i<wheels.Length;i++){
            bool touching=wheels[i].GetGroundHit(out var hit);
            var collider=touching?hit.collider:null;
            if(groundColliders[i]!=collider){
                groundColliders[i]=collider;
                surfaces[i]=collider?collider.GetComponentInParent<TyreSurface>():null;
            }
            if(!touching)continue;
            contactCover[i]=surfaces[i]?surfaces[i].CoverAt(hit.point,hit.normal):RoadCover.Asphalt;
            normal+=hit.normal;GroundedCount++;if(i>=2)rearContact=true;
        }
        normal=normal.sqrMagnitude>0?normal.normalized:transform.up;
        var forward=Vector3.ProjectOnPlane(transform.forward,normal).normalized;
        float along=Vector3.Dot(Chassis.linearVelocity,forward);
        float across=Vector3.Dot(Chassis.linearVelocity,Vector3.Cross(normal,forward));
        SignedDriftAngle=across*across+along*along<spec.directionThreshold*spec.directionThreshold?0:Mathf.Atan2(across,along)*Mathf.Rad2Deg;
        DriftAngle=Mathf.Abs(SignedDriftAngle);
        float availableAngle=spec.steeringBySpeed.Evaluate(Speed);
        float yawRate=Vector3.Dot(Chassis.angularVelocity,normal)*Mathf.Rad2Deg;
        UpdateSteering(c,along,Mathf.Sqrt(along*along+across*across),yawRate,availableAngle,dt);
        float angle=steering*availableAngle;
        bool canPowerSlide=c.brake==0 && along>=spec.driftMinSpeed &&
            rearContact && GroundedCount>=3 && !impact;
        if(!spec.poweredDrift || c.hand<=0 || reverse || !EnabledDrive){
            poweredSlide=false;
            driftAge=0;
        }else if(canPowerSlide && Mathf.Abs(angle)>=spec.driftEntryAngle){
            poweredSlide=true;
        }
        // One brake pulse per held drift command, including lift-off entries.
        // Contact loss or an impact ends the pulse without re-arming it on landing.
        if(poweredSlide){
            driftAge+=dt;
            if(impact || GroundedCount<3 || !rearContact)
                driftAge=Mathf.Max(driftAge,spec.driftBrakePulse+dt);
        }
        bool assistSlide=poweredSlide && canPowerSlide;
        if(EnabledDrive && GroundedCount>=3 && along>spec.driftMinSpeed){
            float beta=SignedDriftAngle;
            float predicted=beta-yawRate*spec.yawPreview;
            float allowance=assistSlide?spec.driftSlipAllowance:spec.gripSlipAllowance;
            float correction=predicted-Mathf.Clamp(predicted,-allowance,allowance);
            float lockAngle=spec.steeringBySpeed.Evaluate(0);
            angle=Mathf.Clamp(angle+correction*spec.slipSteerGain,-lockAngle,lockAngle);
        }
        float radius=Mathf.Abs(angle)>.001f?spec.wheelbase/Mathf.Tan(Mathf.Abs(angle)*Mathf.Deg2Rad):float.PositiveInfinity;
        for(int i=0;i<2;i++){
            bool inner=(i==0)==(angle<0);
            float offset=spec.track*.5f*(setup?setup.ackermannFraction:1);
            wheels[i].steerAngle=Mathf.Sign(angle)*Mathf.Atan2(spec.wheelbase,radius+(inner?-offset:offset))*Mathf.Rad2Deg;
        }
        bool releaseBrake=poweredSlide && driftAge>spec.driftBrakePulse;
        float brakeTarget=releaseBrake?0:c.hand;
        hand=Mathf.MoveTowards(hand,brakeTarget,spec.handRamp*dt);
        // Restore lateral authority as sideslip grows so countersteer can catch the tail.
        float gripTarget=assistSlide?c.hand*(1-Mathf.InverseLerp(spec.driftEntryAngle,spec.driftGripRecoveryAngle,DriftAngle)):0;
        gripReduction=Mathf.MoveTowards(gripReduction,gripTarget,spec.driftBlendRate*dt);
        for(int i=0;!setup && i<4;i++){
            var surfaceGrip=groundColliders[i]?WheelGrip(i):Vector2.one;
            var longitudinal=wheels[i].forwardFriction;
            longitudinal.stiffness=spec.longitudinalGrip*surfaceGrip.x;
            wheels[i].forwardFriction=longitudinal;
            var lateral=wheels[i].sidewaysFriction;
            float stiffness=spec.lateralGrip*surfaceGrip.y*(i<2?1:Mathf.Lerp(1,spec.driftRearGrip,gripReduction));
            if(!Mathf.Approximately(stiffness,lateral.stiffness)){
                lateral.stiffness=stiffness;wheels[i].sidewaysFriction=lateral;
            }
        }
        reward.Step(spec,dt,along,DriftAngle,Mathf.Abs(yawRate),
            GroundedCount>=3 && rearContact,c.hand>.1f,c.brake>.05f,impact,EnabledDrive && !reverse && spec.boostGain>0);
        impact=false;
        boost=reward.Remaining>0?Mathf.MoveTowards(boost,1,spec.boostRamp*dt):0;
        float ratio=reverse?spec.gears[0]:spec.gears[Gear];
        if(setup){
            float signedRatio=(reverse?-1:1)*ratio*spec.finalDrive;
            float inertia=spec.wheelMass*wheels[left].radius*wheels[left].radius;
            float reactionLimit=0;
            for(int i=left;i<left+2;i++){
                var wheel=wheels[i];
                reactionLimit+=wheel.brakeTorque;
                if(wheel.GetGroundHit(out var hit))reactionLimit+=Mathf.Max(0,hit.force)*wheel.forwardFriction.stiffness*wheel.radius;
            }
            float torqueAtAxle=driveline.Step(spec,dt,pedal,c.clutch,axleRpm,signedRatio,inertia,reactionLimit,shifted,EnabledDrive,Gear>oldGear && !reverse);
            float limit=setup.differentialPreloadNm+Mathf.Abs(torqueAtAxle)*
                (driveline.ClutchNm>=0?setup.powerLock:setup.coastLock);
            float deltaSpeed=(wheels[left].rpm-wheels[left+1].rpm)*Mathf.PI/30;
            float transfer=DifferentialFraction*Mathf.Clamp(deltaSpeed*inertia/(4*dt),-limit,limit);
            wheels[left].motorTorque=.5f*torqueAtAxle-transfer;
            wheels[left+1].motorTorque=.5f*torqueAtAxle+transfer;
            competitionChassis.Step(c,hand,dt);
            return;
        }
        float engineRpm=Mathf.Max(spec.idle,Mathf.Abs(axleRpm)*spec.finalDrive*ratio);
        float engineTorque=spec.enginePowerMap?spec.enginePowerMap.TorqueNm(engineRpm):spec.engineNm.Evaluate(engineRpm);
        float torque=engineTorque*ratio*spec.finalDrive*spec.efficiency;
        float coupling=spec.handbrakeCutsDrive?1-hand:1;
        torque*= (reverse?-1:1)*(pedal+boost*spec.boostGain)*coupling;
        if(!reverse)torque*=Mathf.Clamp01((spec.poweredTopKph-ForwardSpeed*3.6f)/Mathf.Max(.1f,spec.limiterBandKph));
        float bias=DifferentialFraction*Mathf.Clamp((wheels[left].rpm-wheels[left+1].rpm)*spec.differentialGain,-spec.differentialLimit,spec.differentialLimit);
        // Engine braking follows the same driveline coupling as propulsion.
        float coastBrake=c.throttle<=0 && pedal<=.01f && boost==0 && !poweredSlide
            ? spec.coastTorque*coupling : 0;
        for(int i=0;i<4;i++){
            float drive=torque*.5f;
            if(i>=2 && poweredSlide && releaseBrake && wheels[i].GetGroundHit(out var contact)){
                // Measure driven-wheel overspeed in its contact plane. A locked
                // wheel must be allowed to spin up again after the brake pulse.
                float roadSpeed=Vector3.Dot(Chassis.GetPointVelocity(contact.point),contact.forwardDir);
                float treadSpeed=wheels[i].rpm*(2*Mathf.PI/60)*wheels[i].radius;
                float slip=(treadSpeed-roadSpeed)/Mathf.Max(spec.driftMinSpeed,Mathf.Abs(roadSpeed));
                drive*=1-Mathf.Clamp01((slip-spec.driftWheelSlipTarget)/spec.driftWheelSlipBand);
            }
            bool driven=i==left || i==left+1;
            wheels[i].motorTorque=driven?drive+(i==left?-bias:bias):0;
            wheels[i].brakeTorque=c.brake*spec.brakeNm*.5f*(i<2?spec.brakeFront:1-spec.brakeFront)
                +(i>=2?hand*spec.handbrakeNm:0)+(driven?coastBrake:0);
        }
    }
    public void SampleWheelPresentation(){
        if(Replica || wheelFrame==Time.frameCount)return;
        wheelFrame=Time.frameCount;
        var inverse=Quaternion.Inverse(transform.rotation);
        for(int i=0;i<4;i++){
            var wheel=wheels[i];wheel.GetWorldPose(out var pos,out var rot);
            // Suspension travels along the wheel mount. Keep the visual hub on the rendered chassis
            // even when the physics pose is one fixed step ahead of the interpolated body.
            var axis=wheel.transform.up;
            var mount=wheel.transform.TransformPoint(wheel.center);
            pos=mount+axis*Mathf.Clamp(Vector3.Dot(pos-mount,axis),-wheel.suspensionDistance,0);
            var sample=new WheelPresentation{steer=wheel.steerAngle,cover=RoadCover.Air};
            if(wheel.GetGroundHit(out var hit) && hit.force>0 && hit.normal.y>.3f && !hit.collider.attachedRigidbody){
                var normal=hit.normal;
                float depth=Vector3.Dot(pos-hit.point,normal);
                if(competitionChassis!=null){
                    float deflection=competitionChassis.Deflection(i,hit.force);
                    pos-=normal*deflection;depth-=deflection;
                }
                sample.depth=depth;sample.normal=inverse*normal;
                sample.cover=WheelCover(i);sample.load=hit.force;
                sample.slip=TyreScrubSpeed(wheel,hit,Chassis.GetPointVelocity(hit.point));
            }
            sample.hub=transform.InverseTransformPoint(pos);
            renderedWheels[i]=sample;renderedRotations[i]=inverse*rot;
        }
    }
    void PlaceWheel(int i){
        var sample=renderedWheels[i];var pos=transform.TransformPoint(sample.hub);
        var normal=transform.rotation*sample.normal;
        tires[i].SetPositionAndRotation(pos,transform.rotation*renderedRotations[i]);
        if(carriers!=null && i<carriers.Length && carriers[i])
            carriers[i].SetPositionAndRotation(pos,wheels[i].transform.rotation*Quaternion.Euler(0,sample.steer,0));
        if(contactVisuals!=null)contactVisuals[i].Apply(sample.load>0,pos-normal*sample.depth,normal);
    }
    public bool TyreContact(int i,out WheelPresentation sample,out Vector3 point,out Vector3 normal,out Vector3 forward){
        sample=renderedWheels[i];normal=transform.rotation*sample.normal;
        point=transform.TransformPoint(sample.hub)-normal*sample.depth;
        forward=Vector3.ProjectOnPlane(wheels[i].transform.rotation*Quaternion.Euler(0,sample.steer,0)*Vector3.forward,normal).normalized;
        return sample.load>0;
    }
    void LateUpdate(){
        SampleWheelPresentation();
        for(int i=0;i<4;i++)PlaceWheel(i);
    }
    void OnDestroy(){if(contactVisuals!=null)foreach(var visual in contactVisuals)visual?.Dispose();}
}
}

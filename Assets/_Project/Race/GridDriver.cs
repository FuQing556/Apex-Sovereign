using UnityEngine;

namespace Apex {
public sealed class GridDriver:IDriver {
    enum Style { RearLine, RearDrift, RearHunter, FrontLine, FrontDrift, FrontHunter }
    readonly GridRace race;
    readonly GridEntry self;
    readonly GridRaceSettings tune;
    readonly Style style;
    readonly float[] speedPlan;
    readonly float launchLane;
    float lane,idle,reverseFor,recoverySteer,slideAge,cooldown;
    int slideSign;
    GridEntry passTarget;
    int passSide;
    public bool Drifting=>slideSign!=0;
    public GridEntry Pursuing{get;private set;}
    public GridDriver(GridRace race,GridEntry self):this(race,self,self.role){}
    internal GridDriver(GridRace race,GridEntry self,GridRole drivingRole){
        this.race=race;this.self=self;tune=race.tune;
        launchLane=race.course.HasStartingBoxes?race.route.Offset(self.car.Chassis.position,self.station):
            (self.slot-1.5f)*tune.slotSpacing;
        if(race.course.HasStartingBoxes)lane=launchLane;
        bool touring=self.car.spec.gridDrivingProfile==GridDrivingProfile.Lynk155;
        switch(drivingRole){
            case GridRole.Hunter: style=touring?Style.FrontHunter:Style.RearHunter;break;
            case GridRole.Drift: style=touring?Style.FrontDrift:Style.RearDrift;break;
            default: style=touring?Style.FrontLine:Style.RearLine;break;
        }
        // Target speeds in m/s, cornering and braking accelerations in m/s².
        if(style==Style.RearHunter)speedPlan=race.route.BuildSpeedPlan(float.PositiveInfinity,12,8);
        if(style==Style.FrontLine)speedPlan=race.route.BuildSpeedPlan(56,17,9);
        if(style==Style.FrontDrift)speedPlan=race.route.BuildSpeedPlan(55,16,9);
        if(style==Style.FrontHunter)speedPlan=race.route.BuildSpeedPlan(57,17,9);
    }
    // The touring car passes the next car on the road, even when the leader is far ahead.
    void ChoosePassingLane(float s,float bend,ref float desiredLane){
        GridEntry next=null;float nearest=tune.attackDistance;
        foreach(var rival in race.entries){
            if(rival==self || rival.Finished || !rival.car.gameObject.activeInHierarchy)continue;
            float gap=race.route.Delta(rival.station,s);
            if(gap>0 && gap<nearest){nearest=gap;next=rival;}
        }
        if(passTarget!=null && !passTarget.Finished && passTarget.car.gameObject.activeInHierarchy){
            float gap=race.route.Delta(passTarget.station,s);
            if(gap>-5 && gap<tune.attackDistance)next=passTarget;
        }
        if(next!=passTarget){
            passTarget=next;
            if(next!=null){
                float rivalLane=race.route.Offset(next.car.Chassis.position,next.station);
                passSide=Mathf.Abs(bend)>.003f?(int)Mathf.Sign(bend):(rivalLane>=0?-1:1);
                if(Mathf.Abs(rivalLane+passSide*tune.trafficClearance)>6)passSide=-passSide;
            }
        }
        Pursuing=next;
        if(next!=null)desiredLane=Mathf.Clamp(race.route.Offset(next.car.Chassis.position,next.station)+passSide*tune.trafficClearance,-6,6);
    }
    public DriveCommand Read(){
        var route=race.route;var car=self.car;float dt=Time.fixedDeltaTime;
        float s=self.station,v=car.Speed,beta=car.SignedDriftAngle;
        float yaw=Vector3.Dot(car.Chassis.angularVelocity,car.transform.up)*Mathf.Rad2Deg;
        var pos=car.Chassis.position;
        var leader=race.ActiveLeader;
        Pursuing=style==Style.RearHunter && leader!=self?leader:null;
        float look=tune.lookBase+tune.lookSeconds*v;
        float pace=route.Pace(s,speedPlan),desiredLane=0;
        float bend=route.Bend(s+look);
        // Leave room on entry, then turn in late to preserve speed on the driven front tyres.
        if(style==Style.FrontLine && Mathf.Abs(bend)>route.driftCurvature*.5f && Mathf.Abs(bend)>Mathf.Abs(route.Bend(s))+.001f)
            desiredLane=-Mathf.Sign(bend)*1.2f;
        if(self.passed==0){
            float travel=race.course.HasStartingBoxes?route.Delta(s,route.Gate(0)):s;
            desiredLane=launchLane*Mathf.Clamp01(1-travel/60);
        }
        bool attack=false;
        if(style==Style.FrontHunter)ChoosePassingLane(s,bend,ref desiredLane);
        if(style==Style.RearHunter && Pursuing!=null){
            var delta=Pursuing.car.Chassis.position-pos;
            float gap=route.Delta(Pursuing.station,s);
            attack=gap>=-2 && gap<tune.attackDistance && delta.sqrMagnitude<tune.attackDistance*tune.attackDistance;
            if(attack)desiredLane=Mathf.Clamp(route.Offset(Pursuing.car.Chassis.position,Pursuing.station),-6,6);
        }
        // Each driver sees the actual neighbours, including a player on a different line.
        foreach(var other in race.entries){
            if(other==self || other.Finished || !other.car.gameObject.activeInHierarchy || (attack && other==Pursuing))continue;
            var rel=car.transform.InverseTransformPoint(other.car.Chassis.position);
            if(rel.z<-.8f || rel.z>look+4 || Mathf.Abs(rel.x)>tune.trafficClearance)continue;
            float theirLane=route.Offset(other.car.Chassis.position,other.station);
            float myLane=route.Offset(pos,s);
            float side=Mathf.Abs(myLane-theirLane)>.25f?Mathf.Sign(myLane-theirLane):(self.slot<other.slot?-1:1);
            if(other!=passTarget)desiredLane=Mathf.Clamp(theirLane+side*tune.trafficClearance,-6,6);
            if(rel.z>0 && rel.z<8 && Mathf.Abs(rel.x)<2.15f)
                pace=Mathf.Min(pace,Mathf.Max(6,other.car.Speed-1));
        }
        lane=Mathf.MoveTowards(lane,desiredLane,dt*5);
        var aim=route.Target(s+look,lane);
        if(attack){
            float forward=Vector3.Dot(Pursuing.car.Chassis.position-pos,car.transform.forward);
            if(forward>4){
                var intercept=Pursuing.car.Chassis.position+Pursuing.car.Chassis.linearVelocity*.24f;
                aim=Vector3.Lerp(aim,intercept,.70f);
            }
        }
        var point=car.transform.InverseTransformPoint(aim);
        float distance=Mathf.Max(2,new Vector2(point.x,point.z).magnitude);
        float k=2*point.x/(distance*distance);
        float angle=Mathf.Atan(car.spec.wheelbase*k)*Mathf.Rad2Deg*(1+.022f*v)+.45f*beta+.09f*(k*v*Mathf.Rad2Deg-yaw);
        if(point.z<0 && Mathf.Abs(beta)<25)angle=Mathf.Sign(point.x)*45;
        bool hand=false;
        float ahead=route.Bend(s+tune.driftLead);
        cooldown=Mathf.Max(0,cooldown-dt);
        if(style==Style.RearDrift && slideSign==0 && cooldown<=0 && v>tune.driftMinSpeed && Mathf.Abs(beta)<16 &&
           Mathf.Abs(ahead)>route.driftCurvature && Mathf.Abs(ahead)>Mathf.Abs(route.Bend(s))+.002f){
            slideSign=(int)Mathf.Sign(ahead);slideAge=0;
        }
        if(style==Style.RearDrift && slideSign!=0){
            slideAge+=dt;
            if(slideAge>2.6f || (slideAge>.65f && (slideSign*route.Bend(s+6)<.009f || Mathf.Abs(beta)>42))){
                slideSign=0;cooldown=1.05f;
            }else if(slideAge<tune.handSeconds && -slideSign*beta<tune.driftAngle*.8f && slideSign*yaw<82){
                hand=true;angle=slideSign*27;
            }else{
                float velK=2*Mathf.Sin(Mathf.Atan2(point.x,point.z)-beta*Mathf.Deg2Rad)/distance;
                float targetSlip=tune.driftAngle*Mathf.Clamp01(slideSign*route.Bend(s+8)/route.driftCurvature);
                float desiredYaw=velK*v*Mathf.Rad2Deg+2.5f*(beta+slideSign*targetSlip);
                angle=Mathf.Atan(car.spec.wheelbase*velK)*Mathf.Rad2Deg+beta+.22f*(desiredYaw-yaw);
            }
        }
        // A short rear-brake pulse rotates the FWD car on entry. Release it as soon as
        // the nose turns in, then pull the car straight using the driven front wheels.
        bool pullOut=false;
        if(style==Style.FrontDrift){
            if(slideSign==0 && cooldown<=0 && v>17 && Mathf.Abs(beta)<7 && Mathf.Abs(ahead)>route.driftCurvature &&
               Mathf.Abs(ahead)>Mathf.Abs(route.Bend(s))+.0015f){
                slideSign=(int)Mathf.Sign(ahead);slideAge=0;
            }
            if(slideSign!=0){
                slideAge+=dt;
                hand=slideAge<.22f && Mathf.Abs(beta)<6 && slideSign*yaw<40;
                if(hand)angle+=slideSign*4;
                else pullOut=true;
                if(slideAge>.65f || Mathf.Abs(beta)>16){slideSign=0;cooldown=1.1f;}
            }
        }
        if(v<1.7f && reverseFor<=0)idle+=dt;else idle=0;
        if(idle>tune.stuckSeconds){
            reverseFor=tune.reverseSeconds;recoverySteer=point.x>=0?-1:1;idle=0;slideSign=0;
        }
        if(reverseFor>0){reverseFor-=dt;return new DriveCommand{reverse=true,throttle=.38f,steer=recoverySteer*.65f};}
        float lockAngle=Mathf.Max(1,car.spec.steeringBySpeed.Evaluate(v));
        float error=pace-v;
        float throttle=hand?0:Mathf.Clamp01(.30f+error*.38f);
        float brake=hand?0:Mathf.Clamp01((-error-.7f)*.23f);
        if(style==Style.RearLine && Mathf.Abs(beta)>10)
            throttle*=Mathf.InverseLerp(28,10,Mathf.Abs(beta));
        if(pullOut && brake==0)throttle=Mathf.Max(throttle,.65f);
        return new DriveCommand{steer=Mathf.Clamp(angle/lockAngle,-1,1),hand=hand?1:0,
            throttle=throttle,brake=brake};
    }
}
}

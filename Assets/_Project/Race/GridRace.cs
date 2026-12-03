using System;
using UnityEngine;

namespace Apex {
public enum GridRole { Player, Line, Drift, Hunter }
public sealed class GridEntry {
    static readonly string[] Names={"玩家","走线手","漂移手","追击手"};
    public readonly RaceCar car;
    public readonly GridRole role;
    public readonly GridLivery livery;
    public readonly int slot;
    public readonly Pose startPose;
    public string account;
    public bool retired;
    public string Name=>string.IsNullOrEmpty(account)?Names[(int)role]+" "+car.spec.factoryRaceNumber:account;
    public int passed, next=1;
    public float station,progress,finish=float.PositiveInfinity;
    public bool Finished=>!float.IsPositiveInfinity(finish);
    public Vector3 previous;
    public GridEntry(RaceCar car,GridRole role,GridLivery livery,int slot){
        this.car=car;this.role=role;this.livery=livery;this.slot=slot;previous=car.Chassis.position;
        startPose=new Pose(previous,car.Chassis.rotation);
    }
}
public sealed class GridRace {
    public readonly GridEntry[] entries,order;
    public readonly GridRoute route;
    public readonly Circuit course;
    public readonly GridRaceSettings tune;
    readonly int localSeat;
    readonly float startRunup;
    public GridEntry Player=>entries[localSeat];
    public GridEntry Watching{get;private set;}
    public float Deadline {
        get {
            float firstFinish=float.PositiveInfinity;
            foreach(var entry in entries)firstFinish=Mathf.Min(firstFinish,entry.finish);
            return firstFinish+tune.finishWindow;
        }
    }
    int finishCount;
    public GridEntry ActiveLeader {get{foreach(var e in order)if(!e.Finished && !e.retired)return e;return null;}}
    public GridRace(Circuit course,RoadLayout layout,GridRaceSettings settings,RaceCar chosen,RaceCar[] garage,
        bool pure,int selected,WorkshopCatalog catalog,TyreMarkField marks,DrivingSounds sounds,
        RaceSeat[] seats=null,int localSeat=0,bool replicas=false){
        this.localSeat=localSeat;
        int count=seats?.Length??4;
        entries=new GridEntry[count];order=new GridEntry[count];
        this.course=course;tune=settings;route=new GridRoute(course,layout,tune);
        // The first interval starts behind the last box and ends at gate 1.
        // This preserves ordering before the line and the non-negative wire format.
        startRunup=course.HasStartingBoxes?(count+1)*course.startingBoxSpacing.y:0;
        var pool=pure?null:Array.FindAll(garage,car=>car && car.spec && car.spec.competition);
        var slots=new[]{0,1,2,3};Shuffle(slots,0);
        var skins=new[]{0,1,2,3};(skins[0],skins[selected])=(skins[selected],skins[0]);Shuffle(skins,1);
        for(int i=0;i<count;i++){
            var seat=seats?[i];
            if(seat!=null){skins[i]=seat.skin;slots[i]=seat.slot;}
            var prefab=seat!=null?Array.Find(garage,p=>p.spec.name==seat.car):
                i==0 || pure?chosen:pool[UnityEngine.Random.Range(0,pool.Length)];
            var start=course.RaceStart(slots[i],count,tune.slotSpacing,prefab);
            var car=UnityEngine.Object.Instantiate(prefab,start.position,start.rotation);
            var livery=tune.liveries[skins[i]].ForCar(car.spec,skins[i]==0);
            var entry=new GridEntry(car,(GridRole)(seat?.role??i),livery,slots[i]){account=seat?.name};
            if(course.HasStartingBoxes){
                entry.station=route.Station(start.position,route.Gate(0));
                entry.progress=route.Fraction(entry.next,entry.station,startRunup);
            }
            car.name=entry.Name;entries[i]=order[i]=entry;
            if(catalog){
                if(seat!=null)car.FitParts(catalog.differentials[seat.diff],catalog.wheels[seat.wheel]);
                else if(entry.role==GridRole.Player)
                    car.FitParts(catalog.InstalledPart(car.spec,true),catalog.InstalledPart(car.spec,false));
                else car.FitParts(Draw(catalog.differentials),Draw(catalog.wheels));
            }
            entry.livery.Apply(car.gameObject,skins[i]==0);
            if(seat!=null)car.UseRestrictedGears=!seat.full;
            if(marks)marks.Track(car);
            VehicleAudio.Attach(car,sounds);
            if(seat!=null && i!=localSeat && (replicas || seat.role==0)){car.MakeReplica();continue;}
            if(entry.role!=GridRole.Player){
                car.UseRestrictedGears=entry.role!=GridRole.Hunter;
                car.Driver=new GridDriver(this,entry);
            }
        }
        Watching=Player;
        if(course.HasStartingBoxes)Array.Sort(order,Compare);
    }
    static WorkshopCatalog.Part Draw(WorkshopCatalog.Part[] options)=>
        options!=null && options.Length>0?options[UnityEngine.Random.Range(0,options.Length)]:null;
    static void Shuffle(int[] items,int start){
        for(int i=items.Length-1;i>start;i--){int j=UnityEngine.Random.Range(start,i+1);(items[i],items[j])=(items[j],items[i]);}
    }
    public void Withdraw(int index,float confirmedFinish){
        var entry=entries[index];
        if(confirmedFinish>=0){entry.finish=confirmedFinish;return;}
        if(entry.retired)return;
        if(entry.Finished){entry.finish=float.PositiveInfinity;finishCount=Math.Max(0,finishCount-1);}
        entry.retired=true;
        entry.car.gameObject.SetActive(false);
        SortReplicas();
    }
    public void Green(){foreach(var e in entries){e.previous=e.car.Chassis.position;e.car.EnabledDrive=true;}}
    public int Lap(GridEntry e)=>Mathf.Min(course.laps,1+e.passed/course.gates.Length);
    public void ResetPlayer(){
        ResetEntry(Player);
    }
    public void ResetEntry(GridEntry entry){
        ResetEntryAt(entry,entry.car.Chassis.position);
    }
    public void ResetEntryAt(GridEntry entry,Vector3 position){
        int last=(entry.next+course.gates.Length-1)%course.gates.Length;
        entry.previous=position;entry.station=route.Gate(last);
    }
    public void SortReplicas(){
        Array.Sort(order,Compare);
        Watching=Player.Finished && ActiveLeader!=null?ActiveLeader:Player;
    }
    public bool Step(float now,float dt){
        foreach(var e in entries){
            if(!e.retired && !e.car.Replica)Advance(e,e.car.Chassis.position,now,dt);
        }
        Array.Sort(order,Compare);
        if(Watching.Finished && ActiveLeader!=null)Watching=ActiveLeader;
        return Array.TrueForAll(entries,e=>e.Finished || e.retired) || now>=Deadline;
    }
    public void Advance(GridEntry e,Vector3 pos,float now,float dt){
            e.station=route.Station(pos,e.station);
            if(e.Finished)return;
            if(course.Crossed(e.next,e.previous,pos)){
                var gate=course.gates[e.next];
                float a=Vector3.Dot(e.previous-gate.position,gate.forward),b=Vector3.Dot(pos-gate.position,gate.forward);
                float crossTime=now-dt+dt*Mathf.Clamp01(-a/(b-a));
                if(crossTime<=Deadline){
                    e.passed++;e.next=(e.next+1)%course.gates.Length;
                    if(e.passed==course.gates.Length*course.laps){
                        e.finish=crossTime;
                        float parkAt=tune.firstParkingStation+(entries.Length-1-finishCount++)*tune.parkingInterval;
                        if(!e.car.Replica)e.car.Driver=new FinishDriver(this,e,parkAt);
                    }
                }
            }
            e.previous=pos;e.progress=e.passed+route.Fraction(e.next,e.station,e.passed==0?startRunup:0);
    }
    public void ParkLocal(){
        int rank=Array.IndexOf(order,Player);
        Player.car.Driver=new FinishDriver(this,Player,tune.firstParkingStation+(entries.Length-1-rank)*tune.parkingInterval);
    }
    public void LocateLocal(){Player.station=route.Station(Player.car.Chassis.position,Player.station);}
    static int Compare(GridEntry a,GridEntry b){
        int c=a.retired.CompareTo(b.retired);
        if(c!=0)return c;
        c=a.finish.CompareTo(b.finish);
        if(c!=0)return c;
        c=b.progress.CompareTo(a.progress);return c!=0?c:a.slot.CompareTo(b.slot);
    }
    // Roll out to staggered positions along the verge. Finished cars still have solid bodies.
    sealed class FinishDriver:IDriver {
        readonly GridRace race;
        readonly GridEntry entry;
        readonly float end;
        bool parked;
        public FinishDriver(GridRace race,GridEntry entry,float end){this.race=race;this.entry=entry;this.end=end;}
        public DriveCommand Read(){
            var car=entry.car;
            float remaining=race.route.Delta(end,entry.station);
            if(remaining<1 || parked){parked=true;return new DriveCommand{brake=1};}
            var target=race.route.Target(entry.station+Mathf.Min(remaining,Mathf.Max(8,car.Speed*.65f)),race.tune.parkingOffset);
            var p=car.transform.InverseTransformPoint(target);
            float angle=Mathf.Atan2(2*car.spec.wheelbase*p.x,Mathf.Max(1,p.x*p.x+p.z*p.z))*Mathf.Rad2Deg;
            float pace=Mathf.Min(17,Mathf.Sqrt(5*remaining));
            return new DriveCommand{steer=Mathf.Clamp(angle/car.spec.steeringBySpeed.Evaluate(car.Speed),-1,1),
                throttle=Mathf.Clamp01((pace-car.Speed)*.25f),brake=Mathf.Clamp01((car.Speed-pace)*.25f)};
        }
    }
    public void Stop(){foreach(var e in entries)e.car.EnabledDrive=false;}
}
}

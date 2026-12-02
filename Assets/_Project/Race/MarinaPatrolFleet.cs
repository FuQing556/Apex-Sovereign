using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace Apex {
[DisallowMultipleComponent]
public sealed class MarinaPatrolFleet : MonoBehaviour {
    static readonly ProfilerMarker Cost=new("Apex.Marina.Patrol");
    readonly List<MarinaBroadcastDrone> aircraft=new(12);
    Circuit course;
    Camera observer;
    RaceSession session;
    readonly MarinaPatrolCoverage coverage=new();
    readonly List<MarinaBroadcastDrone> lit=new(MarinaPatrolCoverage.Seats);
    MarinaBroadcastDrone retiring;
    float nextAssignment;
    Vector3 lastEye;
    Mesh optics;
    Material signal,shaft;
    internal float WaterLevel {get;private set;}

    internal bool Join(MarinaBroadcastDrone drone,Circuit circuit) {
        if(!course){
            course=circuit;
            var water=course.transform.Find("Marina reservoir and river");
            WaterLevel=water && water.TryGetComponent<MeshRenderer>(out var surface)?surface.bounds.center.y:course.transform.position.y;
        }
        if(!shaft)shaft=Resources.Load<Material>("MarinaPatrolShaft");
        if(!signal){
            var shader=Resources.Load<Shader>("MarinaPatrolSignals");
            if(shader)signal=new Material(shader){name="Patrol navigation optics"};
        }
        if(!optics)optics=MarinaBroadcastDrone.MakeSignals();
        if(!shaft || !signal)return false;
        if(!aircraft.Contains(drone))aircraft.Add(drone);
        nextAssignment=0;
        return true;
    }

    internal void Equip(MarinaBroadcastDrone drone)=>drone.InstallOptics(optics,signal,shaft);
    internal void Leave(MarinaBroadcastDrone drone){
        aircraft.Remove(drone);
        lit.Remove(drone);coverage.Selected.Remove(drone);
        if(drone==retiring)retiring=null;
        nextAssignment=0;
    }

    void LateUpdate(){
        using var sample=Cost.Auto();
        if(aircraft.Count==0)return;
        if(!observer || !observer.isActiveAndEnabled)observer=Camera.main;
        var eye=observer?observer.transform.position:course.transform.position;
        float now=Time.time,dt=Time.deltaTime;
        for(int i=0;i<aircraft.Count;i++)aircraft[i].Fly(now,dt,eye);
        if(now>=nextAssignment || (eye-lastEye).sqrMagnitude>25*25 || !observer){
            nextAssignment=now+.14f;lastEye=eye;
            if(!session)session=FindAnyObjectByType<RaceSession>();
            bool economy=MarinaWeather.IsRaining && MarinaWeather.Selected==MarinaWeather.Mode.RainEconomy;
            coverage.Plan(aircraft,session,observer,economy,now);
        }
        UpdateLamps(now,dt);
    }

    void UpdateLamps(float now,float dt){
        var wanted=coverage.Selected;
        for(int seat=0;seat<wanted.Count;seat++){
            var next=wanted[seat];
            if(lit.Contains(next))continue;
            // Hand over the same car whenever there is a departing light on it.
            // Taking another driver's donor would temporarily light A twice and leave B dark.
            bool canSwap=!retiring || retiring==next;
            int donor=canSwap?FindDonor(coverage.TargetAt(seat),true):-1;
            if(donor>=0){retiring=lit[donor];lit[donor]=next;continue;}
            if(lit.Count<wanted.Count){
                if(retiring==next)retiring=null;
                lit.Add(next);
                continue;
            }
            if(!canSwap)continue;
            donor=FindDonor(coverage.TargetAt(seat),false);
            if(donor>=0){retiring=lit[donor];lit[donor]=next;}
        }
        for(int i=lit.Count-1;i>=0;i--){
            var drone=lit[i];int index=wanted.IndexOf(drone);
            if(index>=0){
                var target=coverage.TargetAt(index);
                if(target && (!drone.BeamVisible || target!=drone.TrackedCar))coverage.BeginPass(target,now);
                drone.SetTarget(target,now);
            }
            drone.Illuminate(index>=0 || AwaitingReplacement(drone.TrackedCar),now,dt);
            if(!drone.BeamVisible){drone.SetTarget(null,now);lit.RemoveAt(i);}
        }
        if(retiring){
            retiring.Illuminate(false,now,dt);
            if(!retiring.BeamVisible){retiring.SetTarget(null,now);retiring=null;}
        }
    }

    int FindDonor(RaceCar target,bool sameCar){
        for(int i=0;i<lit.Count;i++){
            var light=lit[i];
            if(coverage.Selected.Contains(light))continue;
            if(sameCar?light.TrackedCar==target:!AwaitingReplacement(light.TrackedCar))return i;
        }
        return -1;
    }

    bool AwaitingReplacement(RaceCar car){
        if(!car || !car.gameObject.activeInHierarchy)return false;
        var wanted=coverage.Selected;
        for(int i=0;i<wanted.Count;i++)
            if(coverage.TargetAt(i)==car && !lit.Contains(wanted[i]))return true;
        return false;
    }

    void OnDisable(){
        foreach(var drone in aircraft){
            drone.SetTarget(null,Time.time);
            drone.Extinguish();
        }
        retiring=null;lit.Clear();coverage.Reset();
        nextAssignment=0;
    }
    void OnDestroy(){
        if(signal)Destroy(signal);
        if(optics)Destroy(optics);
    }
}
}

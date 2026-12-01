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
    MarinaBroadcastDrone first,second;
    float nextAssignment;
    Vector3 lastEye;
    bool economy;
    Mesh optics;
    Material signal,shaft;
    MarinaPatrolRoute fallback;

    internal bool Join(MarinaBroadcastDrone drone,Circuit circuit) {
        if(!course)course=circuit;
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
    internal void Leave(MarinaBroadcastDrone drone){aircraft.Remove(drone);nextAssignment=0;}

    internal MarinaPatrolRoute LegacyRoute(){
        if(fallback)return fallback;
        // Old scene snapshots only have an anchor transform. Give them a closed
        // flight path without a scene migration or a second set of render assets.
        var line=course.mapCenterline;
        int count=Mathf.Clamp(line.Length,3,384);
        fallback=ScriptableObject.CreateInstance<MarinaPatrolRoute>();
        fallback.hideFlags=HideFlags.DontSave;fallback.points=new Vector3[count];
        for(int i=0;i<count;i++){
            int j=i*line.Length/count;
            fallback.points[i]=course.transform.InverseTransformPoint(line[j]+Vector3.up*24);
        }
        return fallback;
    }

    int Reservations(RaceCar car,MarinaBroadcastDrone owner){
        int total=0;
        for(int i=0;i<aircraft.Count;i++)
            if(aircraft[i]!=owner && aircraft[i].TrackedCar==car)total++;
        return total;
    }

    void Assign(MarinaBroadcastDrone drone){
        RaceCar best=null;
        float bestCost=float.PositiveInfinity;
        void Consider(RaceCar car) {
            if(!car || !car.gameObject.activeInHierarchy || !car.Chassis)return;
            Vector3 roof=car.transform.position+car.transform.up*.7f;
            var delta=roof-drone.transform.position;
            bool held=car==drone.TrackedCar;
            float radius=held?175:155;
            if(delta.y>=-3 || delta.sqrMagnitude>radius*radius)return;
            float cost=delta.magnitude+Reservations(car,drone)*33-(held?21:0)-(session.Car==car?8:0);
            if(cost>=bestCost || !drone.HasSight(roof))return;
            bestCost=cost;best=car;
        }
        if(session){
            var grid=session.Grid;
            if(grid?.entries!=null){
                foreach(var entry in grid.entries)
                    if(entry!=null && !entry.retired)Consider(entry.car);
            }else Consider(session.Car);
        }
        drone.SetTarget(best);
    }

    void LateUpdate(){
        using var sample=Cost.Auto();
        if(aircraft.Count==0)return;
        if(!observer || !observer.isActiveAndEnabled)observer=Camera.main;
        var eye=observer?observer.transform.position:course.transform.position;
        float now=Time.time,dt=Time.deltaTime;
        for(int i=0;i<aircraft.Count;i++)aircraft[i].Fly(now,dt,eye);
        if(now>=nextAssignment || (eye-lastEye).sqrMagnitude>25*25){
            nextAssignment=now+.14f;lastEye=eye;
            economy=MarinaWeather.IsRaining && MarinaWeather.Selected==MarinaWeather.Mode.RainEconomy;
            if(!session)session=FindAnyObjectByType<RaceSession>();
            var oldFirst=first;var oldSecond=second;
            first=second=null;
            var gaze=observer?observer.transform.forward:Vector3.forward;
            float top=float.PositiveInfinity,runnerUp=float.PositiveInfinity;
            foreach(var drone in aircraft){
                var separation=drone.transform.position-eye;
                if(!observer || separation.sqrMagnitude>325*325){
                    drone.SetTarget(null);continue;
                }
                Assign(drone);
                var poi=drone.TrackedCar?drone.TrackedCar.transform.position:drone.transform.position;
                float near=Mathf.Min(separation.magnitude,(poi-eye).magnitude);
                if(near>178 || (!drone.TrackedCar && separation.sqrMagnitude>170*170))continue;
                // A drone can be behind the camera and still light the bonnet ahead.
                if(Vector3.Dot(gaze,separation)<-22 && Vector3.Dot(gaze,poi-eye)<-10)continue;
                float score=.71f*near+.29f*separation.magnitude-(drone.TrackedCar?28:0);
                if(drone==oldFirst || drone==oldSecond)score-=12;
                if(score<top){second=first;runnerUp=top;first=drone;top=score;}
                else if(score<runnerUp){second=drone;runnerUp=score;}
            }
        }
        foreach(var drone in aircraft)
            drone.Illuminate(observer && (drone==first || (!economy && drone==second)),now,dt);
    }

    void OnDisable(){foreach(var drone in aircraft)drone.Illuminate(false,0,0);}
    void OnDestroy(){
        if(fallback)Destroy(fallback);
        if(signal)Destroy(signal);
        if(optics)Destroy(optics);
    }
}
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Apex {
// Match at most four race seats to visible aircraft. A drone that is dark
// cannot reserve a car. Keeping all sixteen seat combinations lets a flexible
// aircraft yield to one that can see only a single driver.
internal sealed class MarinaPatrolCoverage {
    internal const int Seats=4;
    const int Masks=1<<Seats;
    const float PassDuration=2.6f,BetweenPasses=13f;
    readonly RaceCar[] cars=new RaceCar[Seats];
    // A car keeps its own quiet interval even if the camera turns away or a
    // different aircraft takes over. Index this by grid slot, not visible order.
    readonly RaceCar[] passOwners=new RaceCar[Seats];
    readonly float[] passStarted=new float[Seats];
    readonly bool[] visible=new bool[Seats];
    readonly Vector3[] roofs=new Vector3[Seats];
    readonly float[] viewerDistance=new float[Seats];
    readonly float[] pairCost=new float[Seats],cost=new float[Masks];
    readonly MarinaBroadcastDrone[,] picks=new MarinaBroadcastDrone[Masks,Seats];
    readonly List<MarinaBroadcastDrone> nearby=new(12);
    readonly List<MarinaBroadcastDrone> selected=new(Seats);
    readonly RaceCar[] selectedTargets=new RaceCar[Seats];
    int humans,count;
    internal List<MarinaBroadcastDrone> Selected=>selected;
    internal RaceCar TargetAt(int index)=>selectedTargets[index];
    void Select(MarinaBroadcastDrone drone,RaceCar target){
        selectedTargets[selected.Count]=target;selected.Add(drone);
    }

    internal void Plan(List<MarinaBroadcastDrone> fleet,RaceSession session,Camera camera,bool economy,float now){
        nearby.Clear();
        if(!camera){selected.Clear();return;}
        CollectCars(session,camera,now);
        int heldPeople=0;
        foreach(var drone in selected){
            if(!drone.BeamVisible || !drone.TrackedCar)continue;
            for(int s=0;s<count;s++)if(cars[s]==drone.TrackedCar)heldPeople|=humans&(1<<s);
        }
        selected.Clear();
        int limit=session && session.Grid!=null?(economy?2:4):(economy?1:2);
        Array.Fill(cost,float.PositiveInfinity);cost[0]=0;
        var eye=camera.transform.position;
        int masks=1<<count;
        foreach(var drone in fleet){
            if((drone.transform.position-eye).sqrMagnitude>325*325)continue;
            nearby.Add(drone);
            for(int s=0;s<count;s++)pairCost[s]=Pair(drone,s,now);
            // Descending masks allow this aircraft to be chosen just once.
            for(int mask=masks-1;mask>=0;mask--){
                if(float.IsPositiveInfinity(cost[mask]))continue;
                for(int s=0;s<count;s++){
                    int bit=1<<s,next=mask|bit;
                    if(next==mask)continue;
                    float total=cost[mask]+pairCost[s];
                    if(total>=cost[next])continue;
                    cost[next]=total;
                    for(int k=0;k<count;k++)picks[next,k]=k==s?drone:picks[mask,k];
                }
            }
        }
        int best=0,bestRank=0;
        for(int mask=1;mask<masks;mask++){
            if(float.IsPositiveInfinity(cost[mask]))continue;
            int people=Bits(mask&humans),covered=Bits(mask);
            if(covered>Math.Max(limit,people))continue;
            // With fewer aircraft than drivers, the incumbent driver keeps the
            // light as long as a valid match exists. Another available human
            // takes precedence over that preference when capacity grows.
            int rank=(people*(Seats+1)+Bits(mask&heldPeople))*(Seats+1)+covered;
            if(rank>bestRank || (rank==bestRank && cost[mask]<cost[best])){
                best=mask;bestRank=rank;
            }
        }
        // Admit covered people before AI when only one handover can overlap.
        AddPairs(best&humans,best);
        AddPairs(best&~humans,best);
        int tracking=selected.Count;
        int searchBudget=Math.Min(Math.Max(0,limit-tracking),economy?1:2);
        if(searchBudget>0)SelectSearch(searchBudget,camera,now);
    }

    void CollectCars(RaceSession session,Camera camera,float now){
        humans=count=0;
        if(!session)return;
        if(session.Grid==null){AddCar(0,session.Car,true,camera,now);return;}
        var entries=session.Grid.entries;
        for(int i=0;i<Math.Min(entries.Length,Seats);i++){
            var entry=entries[i];
            if(entry!=null && !entry.retired && !entry.Finished)AddCar(i,entry.car,entry.role==GridRole.Player,camera,now);
        }
    }

    void AddCar(int slot,RaceCar car,bool human,Camera camera,float now){
        if(!car || !car.Chassis || !car.gameObject.activeInHierarchy)return;
        if(passOwners[slot]!=car){
            passOwners[slot]=car;
            passStarted[slot]=float.NegativeInfinity;
        }
        float elapsed=now-passStarted[slot];
        if(elapsed>=PassDuration && elapsed<PassDuration+BetweenPasses)return;
        cars[count]=car;
        var p=car.transform.position;
        roofs[count]=p+car.transform.up*.7f;
        viewerDistance[count]=Vector3.Distance(camera.transform.position,roofs[count]);
        visible[count]=viewerDistance[count]<24 || InView(camera,p,.21f);
        if(human)humans|=1<<count;
        count++;
    }

    // Start the clock only when this plane actually gets a light. Crossfading
    // to another aircraft cannot buy extra time for the same car.
    internal void BeginPass(RaceCar car,float now){
        for(int i=0;i<Seats;i++){
            if(passOwners[i]!=car)continue;
            if(now-passStarted[i]>=PassDuration+BetweenPasses)passStarted[i]=now;
            return;
        }
    }

    internal void Reset(){
        selected.Clear();
        Array.Clear(passOwners,0,passOwners.Length);
    }

    float Pair(MarinaBroadcastDrone drone,int seat,float now){
        if(!visible[seat])return float.PositiveInfinity;
        var car=cars[seat];
        bool held=drone.BeamVisible && drone.TrackedCar==car;
        var roof=roofs[seat];
        var delta=roof-drone.transform.position;
        float distance=delta.sqrMagnitude;
        if(!drone.CanInspect(car,roof,held,now))return float.PositiveInfinity;
        float eyeDistance=viewerDistance[seat];
        if(eyeDistance>(held?267:240))return float.PositiveInfinity;
        bool clear=drone.HasSight(roof);
        if(held && clear)drone.LastClearSight=now;
        if(!clear && (!held || now-drone.LastClearSight>.42f))return float.PositiveInfinity;
        float value=Mathf.Sqrt(distance)+.15f*eyeDistance;
        if(held)value-=now-drone.TargetSince<2.2f?88:34;
        return value;
    }

    void AddPairs(int seats,int best){
        for(int s=0;s<count;s++)if((seats&(1<<s))!=0)Select(picks[best,s],cars[s]);
    }

    void SelectSearch(int budget,Camera camera,float now){
        var eye=camera.transform.position;
        // At most two atmospheric sweeps, regardless of how many empty seats
        // or invisible opponents are elsewhere on the circuit.
        float firstScore=float.PositiveInfinity,secondScore=float.PositiveInfinity;
        MarinaBroadcastDrone first=null,second=null;
        foreach(var drone in nearby){
            if(selected.Contains(drone))continue;
            drone.UpdateSearch(now);
            var p=drone.transform.position;var target=drone.SearchPoint;
            bool held=drone.BeamVisible && !drone.TrackedCar;
            float margin=held?.2f:.10f;
            float near=Mathf.Min(Vector3.Distance(p,eye),Vector3.Distance(target,eye));
            if(near>(held?267:240))continue;
            if(!InView(camera,target,margin) && !InView(camera,p,margin) && !InView(camera,(p+target)*.5f,margin))continue;
            float score=.71f*near+.29f*Vector3.Distance(p,eye);
            if(held)score-=now-drone.LitSince<2.1f?88:30;
            if(score<firstScore){second=first;secondScore=firstScore;first=drone;firstScore=score;}
            else if(score<secondScore){second=drone;secondScore=score;}
        }
        if(first)Select(first,null);
        if(budget>1 && second)Select(second,null);
    }

    static bool InView(Camera camera,Vector3 point,float margin){
        var p=camera.WorldToViewportPoint(point);
        return p.z>0 && p.x>=-margin && p.x<=1+margin && p.y>=-margin && p.y<=1+margin;
    }
    static int Bits(int n){int count=0;while(n!=0){n&=n-1;count++;}return count;}
}
}

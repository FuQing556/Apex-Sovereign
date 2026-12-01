using System.Collections.Generic;
using UnityEngine;

namespace Apex {
// Bearings are measured in the horizontal plane; distances follow the three-dimensional road.
public sealed class RouteNotes {
    public struct Turn {
        public float start,end;
        public bool right;
        public string label,voice;
    }
    public sealed class Call {
        public string text;
        public bool right;
        public string[] clips;
    }
    readonly GridRoute route;
    public readonly List<Turn> turns=new List<Turn>();
    readonly int[] metres={30,50,75,100,150,200,250,300,400,500,600,800,1000};
    float station,travel,lastApproach,lastStraight;
    public RouteNotes(GridRoute route){
        this.route=route;
        int n=Mathf.RoundToInt(route.length/route.step);
        var signs=new int[n];var curvature=new float[n];
        int boundary=0;
        const int span=4;
        for(int i=0;i<n;i++){
            float s=i*route.step, reach=span*route.step;
            var a=route.Centre(s)-route.Centre(s-reach);
            var b=route.Centre(s+reach)-route.Centre(s);
            a.y=b.y=0;
            float angle=Vector3.SignedAngle(a,b,Vector3.up);
            curvature[i]=angle*Mathf.Deg2Rad/Mathf.Max(.1f,(a.magnitude+b.magnitude)*.5f);
            signs[i]=Mathf.Abs(curvature[i])<.0028f?0:(angle>0?1:-1);
            if(i>0 && signs[i]!=signs[i-1])boundary=i;
        }
        for(int k=0;k<n;){
            int start=k,index=(k+boundary)%n,sign=signs[index];
            do{k++;}while(k<n && signs[(k+boundary)%n]==sign);
            if(sign!=0)BuildTurns(curvature,start+boundary,k+boundary,sign>0);
        }
        turns.Sort((a,b)=>a.start.CompareTo(b.start));Reset(route.Gate(0));
    }
    // A prolonged turn can open up and tighten again without ever changing direction.
    void BuildTurns(float[] curvature,int start,int end,bool right){
        float Bend(int i)=>Mathf.Abs(curvature[i%curvature.Length]);
        int part=start,peak=start,valley=start;
        for(int i=start+1;i<end;i++){
            if(i>valley && (valley-peak)*route.step>=16 && (i-valley)*route.step>=10 &&
                Bend(valley)<Bend(peak)*.47f && Bend(i)>Mathf.Max(.012f,Bend(valley)*2.1f)){
                AddTurn(curvature,part,valley,right);
                part=valley;peak=valley=i;
            }else if(Bend(i)>=Bend(peak)){peak=valley=i;}
            else if(Bend(i)<=Bend(valley))valley=i;
        }
        AddTurn(curvature,part,end,right);
    }
    void AddTurn(float[] curvature,int start,int end,bool right){
        int n=curvature.Length,window=Mathf.RoundToInt(80/route.step);
        float heading=0,peak=0,localHeading=0,maxLocalHeading=0;
        for(int i=start;i<end;i++){
            float bend=Mathf.Abs(curvature[i%n]);
            heading+=bend*route.step;peak=Mathf.Max(peak,bend);
            localHeading+=bend*route.step;
            if(i-start>=window)localHeading-=Mathf.Abs(curvature[(i-window)%n])*route.step;
            maxLocalHeading=Mathf.Max(maxLocalHeading,localHeading);
        }
        if(heading*Mathf.Rad2Deg<13 || (end-start)*route.step<6)return;
        bool hairpin=maxLocalHeading*Mathf.Rad2Deg>=135 && peak>=.025f,tight=peak>=.027f,fast=peak<.011f;
        turns.Add(new Turn{start=start%n*route.step,end=end%n*route.step,right=right,
            label=(right?"右":"左")+(hairpin?"发卡弯":tight?"急弯":fast?"缓弯":"弯"),
            voice=(right?"right":"left")+(hairpin?"hairpin":tight?"tight":fast?"fast":"")});
    }
    public void ResetAtGate(int gate)=>Reset(route.Gate(gate));
    public void Reset(float seed){
        station=seed;travel=seed;lastApproach=lastStraight=float.NegativeInfinity;
    }
    public Call Observe(Vector3 position,Vector3 velocity,bool finalLap){
        float next=route.Station(position,station);
        travel+=route.Delta(next,station);station=next;
        var tangent=(route.Centre(next+4)-route.Centre(next-4)).normalized;
        float speed=Vector3.Dot(velocity,tangent);
        if(speed<1.2f || turns.Count==0 || (position-route.Centre(next)).sqrMagnitude>35*35)return null;
        int index=0;
        while(index<turns.Count && turns[index].start<station)index++;
        if(index==turns.Count)index=0;
        var turn=turns[index];float gap=Mathf.Repeat(turn.start-station,route.length);
        if(finalLap && gap>Mathf.Repeat(route.Gate(0)-station,route.length))return null;
        var previous=turns[(index+turns.Count-1)%turns.Count];
        float straight=Mathf.Repeat(turn.start-previous.end,route.length);
        float target=travel+gap;
        bool approach=gap<=Mathf.Clamp(speed*4.2f+12,45,230);
        if(approach){
            if(target<lastApproach+3)return null;
            lastApproach=target;
        }else{
            if(straight<250 || gap>straight || gap<155 || gap>1050 || target<lastStraight+3 || target<lastApproach+3)return null;
            lastStraight=target;
        }
        int distance=metres[0];
        foreach(int mark in metres)if(Mathf.Abs(mark-gap)<Mathf.Abs(distance-gap))distance=mark;
        var clips=new List<string>();string text="";
        if(!approach){clips.Add("straight");text="直道，";}
        if(gap>=25){text+=distance+" 米，";clips.Add("d"+distance);}
        text+=turn.label;clips.Add(turn.voice);
        var after=turns[(index+1)%turns.Count];
        bool afterFinish=finalLap && Mathf.Repeat(after.start-station,route.length)<gap;
        if(!afterFinish && finalLap)afterFinish=Mathf.Repeat(after.start-station,route.length)>Mathf.Repeat(route.Gate(0)-station,route.length);
        if(approach && turns.Count>1 && !afterFinish && Mathf.Repeat(after.start-turn.start,route.length)<Mathf.Clamp(speed*4,60,140) && Mathf.Repeat(after.start-turn.end,route.length)<40){
            text+=after.right?"接右弯":"接左弯";clips.Add(after.right?"thenright":"thenleft");
        }
        return new Call{text=text,right=turn.right,clips=clips.ToArray()};
    }
}
}

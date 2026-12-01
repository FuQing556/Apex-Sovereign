using System;
using UnityEngine;

namespace Apex {
// Baked circuit-local flight points in travel order. The final leg joins the first point.
public sealed class MarinaPatrolRoute : ScriptableObject {
    public Vector3[] points;
    public MarinaPatrolAirspace airspace;

    [NonSerialized] float[] metres;
    [NonSerialized] Vector3[] headings;
    [NonSerialized] Vector3[] measuredPoints;

    public float LengthMetres { get { Prepare(); return metres[metres.Length-1]; } }

    void OnValidate() { metres=null; headings=null; }

    void Prepare() {
        if(metres!=null && measuredPoints==points)return;
        measuredPoints=points;
        int count=points?.Length??0;
        metres=new float[count+1];
        headings=new Vector3[count];
        for(int i=0;i<count;i++){
            var outgoing=points[(i+1)%count]-points[i];
            var incoming=points[i]-points[(i+count-1)%count];
            metres[i+1]=metres[i]+outgoing.magnitude;
            var mean=outgoing.normalized+incoming.normalized;
            headings[i]=mean.sqrMagnitude>.001f?mean.normalized:outgoing.normalized;
        }
    }

    public void Sample(float distance,out Vector3 position,out Vector3 heading) {
        Prepare();
        float length=metres[metres.Length-1];
        if(length<.1f){position=Vector3.zero;heading=Vector3.forward;return;}
        distance=Mathf.Repeat(distance,length);
        int low=0,high=points.Length;
        while(low+1<high){
            int middle=(low+high)/2;
            if(metres[middle]<=distance)low=middle;else high=middle;
        }
        int next=(low+1)%points.Length;
        float fraction=Mathf.InverseLerp(metres[low],metres[low+1],distance);
        position=Vector3.LerpUnclamped(points[low],points[next],fraction);
        heading=Vector3.LerpUnclamped(headings[low],headings[next],fraction).normalized;
    }

    public float NearestProgress(Vector3 location){
        Prepare();
        if(points==null || points.Length<2 || LengthMetres<.1f)return 0;
        int nearest=0;
        for(int i=1;i<points.Length;i++)
            if((points[i]-location).sqrMagnitude<(points[nearest]-location).sqrMagnitude)nearest=i;
        return metres[nearest]/LengthMetres;
    }
}
}

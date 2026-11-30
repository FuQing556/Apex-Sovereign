using System.Collections.Generic;
using UnityEngine;

namespace Apex.Editor {
// Project the built scene onto a metre grid before allocating any infill parcels.
internal sealed class MarinaCitySites {
    public const int Existing=1,Street=2,Building=4,All=7;
    readonly float cell;
    readonly Rect region,harbourRegion;
    readonly MarinaCitySites streetSurvey;
    readonly Dictionary<Vector2Int,byte> cells=new();
    readonly Dictionary<int,Vector2> shores=new();
    readonly MarinaRiver river;
    public MarinaCitySites(Transform course,MarinaRiver river,MarinaStreets map){
        this.river=river;
        cell=4;
        var bounds=new Bounds(map.main[MarinaCityDistricts.FirstStreet],Vector3.zero);
        for(int i=MarinaCityDistricts.FirstStreet;i<=MarinaCityDistricts.LastStreet;i++)bounds.Encapsulate(map.main[i]);
        bounds.Expand(new Vector3(132,0,132));
        var waterfront=new Bounds(map.main[1150],Vector3.zero);
        for(int i=1150;i<=1400;i++)waterfront.Encapsulate(map.main[i]);
        waterfront.Expand(new Vector3(120,0,120));
        Rect Plan(Bounds b)=>Rect.MinMaxRect(b.min.x,b.min.z,b.max.x,b.max.z);
        streetSurvey=new MarinaCitySites(river,Plan(bounds),Plan(waterfront));
        foreach(var filter in course.GetComponentsInChildren<MeshFilter>()){
            var mesh=filter.sharedMesh;string n=filter.name;
            if(!mesh || n=="City ground" || n=="Marina reservoir and river" || n=="Quays and embankments" ||
               n.StartsWith("Harbour -") || n.StartsWith("Coconut crowns ") || filter.GetComponent<MarinaBroadcastDrone>())continue;
            var v=mesh.vertices;var ix=mesh.triangles;
            var mat=course.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            for(int j=0;j<v.Length;j++)v[j]=mat.MultiplyPoint3x4(v[j]);
            for(int j=0;j<ix.Length;j+=3){
                var a=v[ix[j]];var b=v[ix[j+1]];var c=v[ix[j+2]];
                Triangle(a,b,c);
                if(streetSurvey.Intersects(Mathf.Min(a.x,Mathf.Min(b.x,c.x)),Mathf.Min(a.z,Mathf.Min(b.z,c.z)),
                    Mathf.Max(a.x,Mathf.Max(b.x,c.x)),Mathf.Max(a.z,Mathf.Max(b.z,c.z))))streetSurvey.Triangle(a,b,c);
            }
        }
    }
    // One-metre footprints distinguish the sidewalk from a shop doorway; keep the
    // cheaper four-metre planning grid for the rest of the several-kilometre city.
    MarinaCitySites(MarinaRiver river,Rect region,Rect harbour){this.river=river;this.region=region;harbourRegion=harbour;cell=1;}
    bool Intersects(float xMin,float zMin,float xMax,float zMax){
        bool Touches(Rect area)=>xMin<=area.xMax && zMin<=area.yMax && xMax>=area.xMin && zMax>=area.yMin;
        return Touches(region)||Touches(harbourRegion);
    }
    static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
    Vector2 Grid(Vector3 p)=>new(p.x/cell,p.z/cell);
    void Triangle(Vector3 va,Vector3 vb,Vector3 vc){
        var a=Grid(va);var b=Grid(vb);var c=Grid(vc);
        var ab=b-a;var bc=c-b;var ca=a-c;
        if(Cross(ab,c-a)<0){(b,c)=(c,b);ab=b-a;bc=c-b;ca=a-c;}
        float Slack(Vector2 d)=>-.5f*(Mathf.Abs(d.x)+Mathf.Abs(d.y))-.002f;
        float e0=Slack(ab),e1=Slack(bc),e2=Slack(ca);
        for(int x=Mathf.FloorToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x)));x<=Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x)));x++)
        for(int z=Mathf.FloorToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y)));z<=Mathf.FloorToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y)));z++){
            var p=new Vector2(x+.5f,z+.5f);
            if(Cross(ab,p-a)>=e0 && Cross(bc,p-b)>=e1 && Cross(ca,p-c)>=e2)cells[new Vector2Int(x,z)]=Existing;
        }
    }
    Vector2 WaterRange(int x){
        if(shores.TryGetValue(x,out var range))return range;
        float left=x*cell,right=left+cell;
        range=new Vector2(Mathf.Min(river.Bank(left,true,out _).z,river.Bank(right,true,out _).z)-1,
                          Mathf.Max(river.Bank(left,false,out _).z,river.Bank(right,false,out _).z)+1);
        shores[x]=range;return range;
    }
    bool Footprint(Vector3 p,Vector3 f,float w,float d,int exclude,int mark,bool reserveCoast=false){
        var r=Vector3.Cross(Vector3.up,f);
        float expand=(Mathf.Abs(r.x)+Mathf.Abs(r.z))*cell*.5f;
        var dx=Mathf.Abs(r.x)*w*.5f+Mathf.Abs(f.x)*d*.5f;
        var dz=Mathf.Abs(r.z)*w*.5f+Mathf.Abs(f.z)*d*.5f;
        if(cell==1 && !Intersects(p.x-dx,p.z-dz,p.x+dx,p.z+dz))return true;
        for(int x=Mathf.FloorToInt((p.x-dx)/cell);x<=Mathf.FloorToInt((p.x+dx)/cell);x++){
            var water=WaterRange(x);
            for(int z=Mathf.FloorToInt((p.z-dz)/cell);z<=Mathf.FloorToInt((p.z+dz)/cell);z++){
                float ox=(x+.5f)*cell-p.x,oz=(z+.5f)*cell-p.z;
                if(Mathf.Abs(ox*r.x+oz*r.z)>w*.5f+expand || Mathf.Abs(ox*f.x+oz*f.z)>d*.5f+expand)continue;
                var key=new Vector2Int(x,z);cells.TryGetValue(key,out byte used);
                if(exclude!=0 && ((used&exclude)!=0 || (z+1)*cell>=water.x && z*cell<=water.y ||
                    reserveCoast && river.WaterfrontSightline(new Vector3((x+.5f)*cell,0,(z+.5f)*cell))))return false;
                if(mark!=0)cells[key]=(byte)(used|mark);
            }
        }
        return true;
    }
    public bool Take(Vector3 p,Vector3 f,float w,float d,int exclude,int mark,bool fine=false){
        var survey=fine?streetSurvey:this;
        if(!survey.Footprint(p,f,w,d,exclude,0,(mark&Building)!=0))return false;
        Footprint(p,f,w,d,0,mark);
        streetSurvey.Footprint(p,f,w,d,0,mark);
        return true;
    }
}
}

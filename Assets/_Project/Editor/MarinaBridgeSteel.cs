using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Apex.Editor {
internal sealed class MarinaBridgeSteel {
    const string MeshName="Anderson Bridge steelwork";
    const int Bays=24;
    const float TieHeight=1.14f;
    const int Web=0x919fa1, Flange=0xd6d1be, Gusset=0xb3ae99, Rivet=0xd1c7ad;
    readonly MarinaGeometry steel=new();
    readonly List<Vector3> lights=new();
    readonly Vector3 origin,forward,side;
    readonly float ribOffset,halfSpan;

    MarinaBridgeSteel(MarinaStreets map,MarinaRiver river) {
        origin=map.main[river.bridgeStation];
        forward=river.bridgeForward;
        side=Vector3.Cross(Vector3.up,forward);
        halfSpan=MarinaRiver.BridgeLength*.5f-2;
        ribOffset=map.Width(origin)*.5f+2.95f;
    }
    Vector3 P(Vector2 elevation,float x) => origin+forward*elevation.x+Vector3.up*elevation.y+side*x;
    Vector2 Crown(int bay) {
        float t=bay/(float)Bays;
        return new Vector2(Mathf.Lerp(-halfSpan,halfSpan,t),1.4f+46.4f*t*(1-t));
    }

    // All profiles are wound counterclockwise in the span/height elevation.
    void Plate(float x,float thickness,int colour,params Vector2[] profile) {
        float left=x-thickness*.5f,right=x+thickness*.5f;
        for(int i=0;i<profile.Length;i++) {
            var a=profile[i];var b=profile[(i+1)%profile.Length];
            steel.Quad(P(a,left),P(a,right),P(b,right),P(b,left),colour);
        }
        for(int i=1;i+1<profile.Length;i++) {
            steel.Triangle(P(profile[0],left),P(profile[i],left),P(profile[i+1],left),colour);
            steel.Triangle(P(profile[0],right),P(profile[i+1],right),P(profile[i],right),colour);
        }
    }
    void Strip(Vector2 a,Vector2 b,float x,float thickness,float depth,int colour) {
        var d=(b-a).normalized;
        var edge=new Vector2(-d.y,d.x)*(depth*.5f);
        Plate(x,thickness,colour,a-edge,b-edge,b+edge,a+edge);
    }
    void Girder(Vector2 a,Vector2 b,float x,float depth,float breadth,float web,float flange,int body,int lip) {
        var d=(b-a).normalized;
        var band=new Vector2(-d.y,d.x)*((depth-flange)*.5f);
        Strip(a,b,x,web,depth-2*flange,body);
        Strip(a+band,b+band,x,breadth,flange,lip);
        Strip(a-band,b-band,x,breadth,flange,lip);
    }
    // A closed, shallow domed head on the driving-side face of each plate.
    void Head(Vector2 p,float x,int sign,float radius,int colour) {
        var tip=P(p,x-sign*radius*.45f);
        for(int j=0;j<6;j++) {
            float a=j*(Mathf.PI/3), b=(j+1)*(Mathf.PI/3);
            var q=P(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,x);
            var r=P(p+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*radius,x);
            if(sign>0)steel.Triangle(tip,q,r,colour);else steel.Triangle(tip,r,q,colour);
        }
    }
    void LowerJoint(float s,float x,int sign,bool bearing) {
        float face=x-sign*.225f;
        var p=new Vector2(s,TieHeight);
        float scale=bearing?1.30f:1;
        Vector2 Offset(float along,float h)=>p+new Vector2(along,h)*scale;
        Plate(face,.075f,Gusset,Offset(-.86f,-.27f),Offset(.86f,-.27f),Offset(.86f,.17f),
            Offset(.36f,.98f),Offset(-.36f,.98f),Offset(-.86f,.17f));
        float skin=face-sign*.038f;
        for(int j=-1;j<=1;j++)Head(Offset(j*.56f,-.045f),skin,sign,.060f,Rivet);
        for(int j=-1;j<=1;j+=2) {
            Head(Offset(j*.41f,.32f),skin,sign,.059f,Rivet);
            Head(Offset(j*.24f,.70f),skin,sign,.059f,Rivet);
        }
        if(!bearing)return;
        steel.Box(P(new Vector2(s,.42f),x),1.35f,.51f,2.6f,0x787e7e,forward);
        steel.Box(P(new Vector2(s,.745f),x),1.14f,.14f,2.12f,0x565e62,forward);
        steel.Box(P(new Vector2(s,.90f),x),.87f,.19f,1.69f,0x898675,forward);
        Head(Offset(0,.41f),skin-sign*.02f,sign,.182f,0x7e8178);
    }
    void UpperJoint(Vector2 c,float x,int sign) {
        float face=x-sign*.193f;
        Vector2 Offset(float along,float h)=>c+new Vector2(along,h);
        Plate(face,.064f,0xadaf9f,Offset(-.34f,-.79f),Offset(.34f,-.79f),
            Offset(.64f,-.14f),Offset(.60f,.25f),Offset(-.60f,.25f),Offset(-.64f,-.14f));
        float skin=face-sign*.033f;
        foreach(int j in new[]{-1,1}) {
            Head(Offset(j*.44f,.025f),skin,sign,.051f,Rivet);
            Head(Offset(j*.20f,-.54f),skin,sign,.051f,Rivet);
        }
    }
    void WashFixture(float s,float x,int sign) {
        var foot=new Vector2(s,1.62f);
        steel.Box(P(foot,x-sign*.32f),.28f,.16f,.63f,0x485057,forward);
        steel.Box(P(foot+Vector2.up*.15f,x-sign*.51f),.26f,.22f,.66f,0x313e43,forward);
        var glass=foot+Vector2.up*.27f;
        steel.Box(P(glass,x-sign*.52f),.16f,.025f,.54f,0xffca80,forward);
        lights.Add(P(glass,x-sign*.52f));
    }
    void Rib(int sign) {
        float x=sign*ribOffset;
        Girder(new Vector2(-halfSpan-.8f,TieHeight),new Vector2(halfSpan+.8f,TieHeight),
            x,.72f,.68f,.25f,.12f,Web,0xbebcae);
        for(int k=0;k<=Bays;k++) {
            var c=Crown(k);var foot=new Vector2(c.x,TieHeight);
            bool end=k==0 || k==Bays;
            LowerJoint(c.x,x,sign,end);
            if(!end) {
                UpperJoint(c,x,sign);
                // A break part-way up the post provides a second height sample
                // for the baked grazelight where the pool dies off.
                var middle=Vector2.Lerp(foot,c,.38f);
                Girder(foot,middle,x,.34f,.43f,.13f,.074f,Web,Flange);
                Girder(middle,c,x,.34f,.43f,.13f,.074f,Web,Flange);
            }
            if(k%4==2)WashFixture(c.x,x,sign);
            if(k==Bays)continue;
            var next=Crown(k+1);
            var normal=(next-c).normalized;
            // Following the chord through panel points closes the joints between flanges.
            Girder(c-normal*.04f,next+normal*.04f,x,.91f,.72f,.19f,.105f,Web,Flange);
            if(k<Bays/2)Strip(c,new Vector2(next.x,TieHeight),x,.23f,.34f,0xb4c0be);
            else Strip(foot,next,x,.23f,.34f,0xb4c0be);
        }
    }
    void BakeWash(Mesh mesh) {
        var vertices=mesh.vertices;var normals=mesh.normals;
        var channel=new List<Vector2>(vertices.Length);
        for(int v=0;v<vertices.Length;v++) {
            float power=0;
            foreach(var lamp in lights) {
                var toSteel=vertices[v]-lamp;
                float d2=toSteel.sqrMagnitude;
                if(toSteel.y<=.015f || d2>130)continue;
                var ray=toSteel/Mathf.Sqrt(d2);
                float cone=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.67f,.94f,ray.y));
                float grazing=.42f+.58f*Mathf.Max(0,Vector3.Dot(normals[v],-ray));
                power+=cone*grazing*1.78f/(1+.09f*d2);
            }
            channel.Add(new Vector2(0,power));
        }
        mesh.SetUVs(2,channel);
        EditorUtility.SetDirty(mesh);
    }
    internal static void Build(MarinaStreets map,MarinaRiver river,string folder,Transform parent,Material material) {
        var span=new MarinaBridgeSteel(map,river);
        span.Rib(-1);span.Rib(1);
        var mesh=parent ? span.steel.Save(folder,MeshName,parent,material).GetComponent<MeshFilter>().sharedMesh :
            span.steel.SaveMesh(folder,MeshName);
        span.BakeWash(mesh);
    }

    [MenuItem("Apex/Maps/Refresh Marina bridge steelwork")]
    public static void Refresh() {
        var map=new MarinaStreets();
        Build(map,new MarinaRiver(map),"Assets/_Project/Tracks/MarinaBay",null,null);
        AssetDatabase.SaveAssets();
    }
}
}

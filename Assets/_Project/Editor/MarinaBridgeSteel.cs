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
    readonly List<(Vector3 position,Vector3 aim,Color colour,bool pier)> lights=new();
    readonly MarinaLandmarkLighting festival=new();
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
    static readonly Color ice=new Color32(54,200,255,255),violet=new Color32(160,73,255,255),
        rose=new Color32(255,63,150,255),white=new Color32(255,224,182,255);
    Color SpanColour(float s,int sign){
        float t=Mathf.Clamp01((s/halfSpan+1)*.5f+sign*.025f);
        return t<=.5f?Color.Lerp(ice,violet,Mathf.SmoothStep(0,1,t*2)):
            Color.Lerp(violet,rose,Mathf.SmoothStep(0,1,t*2-1));
    }
    void WashFixture(float s,float x,int sign){
        var foot=new Vector2(s,1.30f);
        steel.Box(P(foot,x-sign*.67f),.29f,.16f,.86f,0x485057,forward);
        steel.Box(P(foot+Vector2.up*.13f,x-sign*.73f),.39f,.20f,.87f,0x313e43,forward);
        var source=P(foot+Vector2.up*.235f,x-sign*.75f);
        var colour=SpanColour(s,sign);
        lights.Add((source,(Vector3.up+side*(sign*.16f)).normalized,colour.linear,false));
        festival.Strip(source-forward*.36f,source+forward*.36f,colour,.108f,2.65f);
        festival.GroundFixture(source,s>0);
    }
    void Fascia(float x,int sign){
        // The two outside galleries wash the masonry below deck and its face
        // towards the river. The upper arch line remains warm at its panel joints.
        for(int end=-1;end<=1;end+=2){
            float s=end*(halfSpan+.7f);
            var colour=SpanColour(s,sign);
            var underside=P(new Vector2(s,-.65f),x+sign*.78f);
            lights.Add((underside,(Vector3.down+forward*(end*.24f)).normalized,colour.linear,true));
            festival.Strip(underside-forward*1.3f,underside+forward*1.3f,colour,.20f,2.55f);
        }
        Vector3 CrownEdge(float t){
            float k=t*Bays;int i=Mathf.Min(Mathf.FloorToInt(k),Bays-1);
            var c=Vector2.Lerp(Crown(i),Crown(i+1),k-i);
            return P(c-Vector2.up*.39f,x-sign*.39f);
        }
        festival.Run(Bays,CrownEdge,t=>SpanColour(Mathf.Lerp(-halfSpan,halfSpan,t),sign),.135f,1.55f);
        for(int j=0;j<4;j++){
            // Grazing the inside lip reveals the riveted pale flange between the linear washers.
            var terminal=Crown(3+6*j);
            var marker=P(terminal+Vector2.up*.37f,x-sign*.39f);
            festival.Strip(marker-forward*.64f,marker+forward*.64f,white,.12f,1.85f);
        }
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
            if(k%2==1)WashFixture(c.x,x,sign);
            if(k==Bays)continue;
            var next=Crown(k+1);
            var normal=(next-c).normalized;
            // Following the chord through panel points closes the joints between flanges.
            Girder(c-normal*.04f,next+normal*.04f,x,.91f,.72f,.19f,.105f,Web,Flange);
            if(k<Bays/2)Strip(c,new Vector2(next.x,TieHeight),x,.23f,.34f,0xb4c0be);
            else Strip(foot,next,x,.23f,.34f,0xb4c0be);
        }
    }
    void BakePierWash(Mesh mesh){
        var vertices=mesh.vertices;var normals=mesh.normals;var paint=mesh.colors32;
        var channel=new List<Vector2>(vertices.Length);
        for(int v=0;v<vertices.Length;v++){
            Color irradiance=Color.black;
            foreach(var lamp in lights){
                if(!lamp.pier)continue;
                var toSteel=vertices[v]-lamp.position;float d2=toSteel.sqrMagnitude;
                if(d2>.0001f && d2<90){
                    var ray=toSteel/Mathf.Sqrt(d2);
                    float along=Vector3.Dot(lamp.aim,ray);
                    // A soft downlight follows the abutment below the outside gallery.
                    float cone=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.85f,along));
                    float facet=.48f+.52f*Mathf.Max(0,Vector3.Dot(normals[v],-ray));
                    irradiance+=lamp.colour*(cone*facet*3.4f/(1+.040f*d2));
                }
            }
            float intensity=irradiance.maxColorComponent;
            Color basePaint=paint[v];
            if(intensity>.001f){
                float amount=1-Mathf.Exp(-intensity);
                // Preserve the unlit concrete between abutment fixtures.
                var source=irradiance/Mathf.Max(.001f,intensity);
                var finish=basePaint.linear;
                var tinted=source*(.8f+.19f*finish.grayscale)+finish*.10f;
                var rgb=Color.Lerp(basePaint,tinted.gamma,Mathf.Sqrt(amount)*.94f);
                rgb.a=Mathf.Max(basePaint.a,Mathf.Min(.92f,amount*.96f));
                paint[v]=rgb;
            }
            channel.Add(Vector2.zero);
        }
        mesh.colors32=paint;mesh.SetUVs(2,channel);EditorUtility.SetDirty(mesh);
    }
    void BakeSteel(Mesh mesh){
        var irradiance=new List<Vector3>(mesh.vertexCount);
        var incoming=new List<Vector3>(mesh.vertexCount);
        foreach(var p in mesh.vertices){
            var energy=Vector3.zero;var average=Vector3.zero;
            foreach(var lamp in lights){
                if(lamp.pier)continue;
                var delta=lamp.position-p;
                float dd=delta.sqrMagnitude;
                if(dd<.0001f || dd>380 || delta.y>-.015f)continue;
                var l=delta/Mathf.Sqrt(dd);
                float cone=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.51f,.94f,-Vector3.Dot(l,lamp.aim)));
                float along=Vector3.Dot(forward,delta);
                float spread=1.1f+.20f*Mathf.Abs(delta.y);
                float fan=Mathf.Exp(-along*along/(spread*spread));
                float power=4.8f*cone*fan/(1+.044f*dd);
                energy+=new Vector3(lamp.colour.r,lamp.colour.g,lamp.colour.b)*power;
                average+=l*power;
            }
            irradiance.Add(energy);
            incoming.Add(average.sqrMagnitude>.00001f?average.normalized:Vector3.down);
        }
        mesh.SetUVs(2,irradiance);mesh.SetUVs(3,incoming);EditorUtility.SetDirty(mesh);
    }
    internal static void Build(MarinaStreets map,MarinaRiver river,string folder,Transform parent,Mesh abutments=null){
        var span=new MarinaBridgeSteel(map,river);
        span.Rib(-1);span.Rib(1);
        span.Fascia(-span.ribOffset,-1);span.Fascia(span.ribOffset,1);
        var steelFinish=MarinaBayBuilder.MaterialAt("Anderson painted steel","Apex/Marina Bridge Steel");
        var mesh=parent ? span.steel.Save(folder,MeshName,parent,steelFinish).GetComponent<MeshFilter>().sharedMesh :
            span.steel.SaveMesh(folder,MeshName);
        span.BakeSteel(mesh);
        if(abutments)span.BakePierWash(abutments);
        if(parent)span.festival.SaveBridge(folder,parent);
    }

    [MenuItem("Apex/Maps/Refresh Marina bridge steelwork")]
    public static void Refresh() {
        var map=new MarinaStreets();
        Build(map,new MarinaRiver(map),"Assets/_Project/Tracks/MarinaBay",null);
        AssetDatabase.SaveAssets();
    }
}
}

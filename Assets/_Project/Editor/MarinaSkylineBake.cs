using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
internal static class MarinaSkylineBake {
    static readonly Vector3 up=Vector3.up;
    static readonly int[] views={0,2,5,7,10,13};
    static readonly int[] facades={0x526a76,0x705d60,0x425e6a,0x5c6479,0x856f68,0x40626a};
    static readonly int[] crowns={0x68e7ff,0xff559a,0x77e9fc};
    const string RoofLightsName="Red aircraft obstruction beacons";
    const string RoofMountsName="Roof beacon pedestals";

    // Preserve the actual highest rendered roof edge. The footprint collider ends
    // below the plant room, and the towers have different crowns and setbacks.
    sealed class Roof {
        public readonly Bounds bounds;
        public float top=float.NegativeInfinity;
        public Vector3 left,right,front,back;

        public Roof(BoxCollider footprint){bounds=footprint.bounds;}

        public void Sample(Vector3 vertex){
            if(vertex.y<bounds.max.y+.3f || vertex.y>bounds.max.y+42 ||
               Mathf.Abs(vertex.x-bounds.center.x)>bounds.extents.x+.8f ||
               Mathf.Abs(vertex.z-bounds.center.z)>bounds.extents.z+.8f)return;
            if(vertex.y>top+.005f){
                top=vertex.y;left=right=front=back=vertex;return;
            }
            if(vertex.y<top-.005f)return;
            if(vertex.x<left.x)left=vertex;
            if(vertex.x>right.x)right=vertex;
            if(vertex.z<back.z)back=vertex;
            if(vertex.z>front.z)front=vertex;
        }
    }

    static Vector2Int RoofCell(Vector3 p)=>new(Mathf.FloorToInt(p.x/80),Mathf.FloorToInt(p.z/80));

    internal static void BakeRoofLights(Circuit course,Transform district,string folder){
        var roofs=course.GetComponentsInChildren<BoxCollider>()
            .Where(c=>c.name=="Building footprint" && c.size.y>=56).Select(c=>new Roof(c)).ToList();
        var blocks=new Dictionary<Vector2Int,List<Roof>>();
        foreach(var roof in roofs){
            var min=RoofCell(roof.bounds.min-Vector3.one);
            var max=RoofCell(roof.bounds.max+Vector3.one);
            for(int x=min.x;x<=max.x;x++)for(int z=min.y;z<=max.y;z++){
                var cell=new Vector2Int(x,z);
                if(!blocks.TryGetValue(cell,out var block))blocks.Add(cell,block=new List<Roof>());
                block.Add(roof);
            }
        }
        var meshes=new List<MeshFilter>();
        foreach(string area in MarinaCurtainWallBake.Districts){
            var bank=course.transform.Find(area);
            if(bank)meshes.Add(bank.GetComponent<MeshFilter>());
        }
        foreach(Transform child in district){
            if(child.name.StartsWith("Skyline lanterns ",StringComparison.Ordinal) ||
               child.name.StartsWith("Skyline view ",StringComparison.Ordinal))meshes.Add(child.GetComponent<MeshFilter>());
        }
        foreach(var filter in meshes){
            if(!filter || !filter.sharedMesh)continue;
            var transform=filter.transform.localToWorldMatrix;
            foreach(var vertex in filter.sharedMesh.vertices){
                var p=transform.MultiplyPoint3x4(vertex);
                if(p.y<54 || !blocks.TryGetValue(RoofCell(p),out var block))continue;
                foreach(var roof in block)roof.Sample(p);
            }
        }
        var lamps=new MarinaSignalLights();
        var mounts=new MarinaGeometry();
        var placed=new List<Vector2>();
        int count=0;
        void Install(Vector3 point,float phase){
            var foot=district.InverseTransformPoint(point);
            mounts.Box(foot+up*.10f,.45f,.2f,.45f,0x666771);
            mounts.Beam(foot+up*.20f,foot+up*1.42f,.12f,0x797b80,6);
            mounts.Box(foot+up*1.44f,.36f,.19f,.36f,0x553331);
            lamps.Add(foot+up*1.66f,new Color32(255,12,6,255),.37f,period:1.60f,phase:phase,duration:.66f,prominence:1.54f);
            count++;
        }
        foreach(var roof in roofs.Where(r=>r.top>0).OrderByDescending(r=>r.top)){
            var centre=new Vector2(roof.bounds.center.x,roof.bounds.center.z);
            float spacing=roof.bounds.size.y>=125?54:79;
            if(placed.Exists(c=>(c-centre).sqrMagnitude<spacing*spacing))continue;
            placed.Add(centre);
            var a=roof.left;var b=roof.right;
            if((roof.front-roof.back).sqrMagnitude>(b-a).sqrMagnitude){a=roof.front;b=roof.back;}
            float phase=Mathf.Repeat(centre.x*.0317f+centre.y*.0981f,1.60f);
            if((b-a).sqrMagnitude>=19*19){Install(a,phase);Install(b,phase);}
            else{
                // A single lamp behind a flat parapet can disappear entirely from the road.
                var road=course.mapCenterline[MarinaStreets.Nearest(course.mapCenterline,roof.bounds.center)];
                var nearest=roof.left;
                foreach(var corner in new[]{roof.right,roof.front,roof.back})
                    if((corner-road).sqrMagnitude<(nearest-road).sqrMagnitude)nearest=corner;
                Install(nearest,phase);
            }
        }
        if(count==0)throw new InvalidOperationException("No high roof surfaces found for Marina obstruction lights.");
        lamps.Save(folder,RoofLightsName,district);
        var mountNode=district.Find(RoofMountsName);
        if(mountNode)mountNode.GetComponent<MeshFilter>().sharedMesh=mounts.SaveMesh(folder,RoofMountsName);
        else mounts.Save(folder,RoofMountsName,district,MarinaBayBuilder.MaterialAt("City night","Apex/Marina Night"));
        Debug.Log($"Marina aviation lights: {count} red beacons across {placed.Count} roofs.");
    }

    [MenuItem("Apex/Maps/Refresh Marina roof obstruction lights")]
    public static void RefreshRoofLights(){
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Refresh roof lights in Edit Mode.");
        const string path="Assets/_Project/Scenes/MarinaBay.unity";
        var scene=SceneManager.GetSceneByPath(path);
        bool opened=!scene.isLoaded;
        if(!opened && scene.isDirty)
            throw new InvalidOperationException("Save pending Marina edits before refreshing the roof lights.");
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try{
            var course=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Circuit>()).Single();
            var district=course.transform.Find("Marina city districts");
            if(!district)throw new InvalidOperationException("Marina city districts have not been built.");
            BakeRoofLights(course,district,"Assets/_Project/Tracks/MarinaBay");
            var marker=district.Find(RoofLightsName);
            AssetDatabase.SaveAssetIfDirty(marker.GetComponent<MeshFilter>().sharedMesh);
            AssetDatabase.SaveAssetIfDirty(marker.GetComponent<MeshRenderer>().sharedMaterial);
            AssetDatabase.SaveAssetIfDirty(district.Find(RoofMountsName).GetComponent<MeshFilter>().sharedMesh);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save Marina roof lights.");
        }finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
    }

    static void CrownLamps(MarinaGeometry g,Vector3 p,Vector3 f,float w,float d,float thickness,int ink){
        var r=Vector3.Cross(up,f);
        for(int side=-1;side<=1;side+=2){
            g.Box(p+f*(side*d*.5f),w,thickness,.17f,ink,f);
            g.Box(p+r*(side*w*.5f),.17f,thickness,d,ink,f);
        }
    }
    // Keep a few dark roofs between crowns. Cluster aluminium, glazing and
    // neon in the existing city material rather than issuing a draw per tower.
    static void SecondaryTowers(List<BoxCollider> candidates,List<Vector3> principal,Transform parent,string path,Material city){
        var blocks=new Dictionary<Vector2Int,MarinaGeometry>();
        var placed=new List<Vector3>();
        foreach(var candidate in candidates){
            var bounds=candidate.bounds;
            var centre=bounds.center;
            float h=candidate.size.y,w=candidate.size.x,d=candidate.size.z;
            int seed=Mathf.Abs(Mathf.FloorToInt(centre.x*1.61f)+Mathf.FloorToInt(centre.z*3.47f));
            if(h<51 || seed%5>2 || principal.Exists(p=>(p-centre).sqrMagnitude<80*80)
                || placed.Exists(p=>(p-centre).sqrMagnitude<70*70))continue;
            placed.Add(centre);
            var key=new Vector2Int(Mathf.FloorToInt(centre.x/350),Mathf.FloorToInt(centre.z/350));
            if(!blocks.TryGetValue(key,out var g)){g=new MarinaGeometry();blocks.Add(key,g);}
            var p=new Vector3(centre.x,bounds.max.y+.65f,centre.z);
            var f=candidate.transform.forward;var r=candidate.transform.right;
            int family=Mathf.Abs(key.x+2*key.y+seed/37)%5;
            int light=family==0 || family==3?0xff559a:0x68e7ff;
            int glazing=family==0?0xd675c5:family==1?0x38cdbc:family==2?0x638bfa:family==3?0xa17ae9:0xee955e;
            int metal=0x39475b;
            switch(seed%3){
            case 0:{
                // A circular viewing gallery stands clear of the rectangular plant floor.
                float radius=Mathf.Min(w,d)*.39f,y=Mathf.Clamp(h*.09f,6.5f,13.5f);
                var baseOfRing=p+up*y;var top=baseOfRing+up*2.75f;
                for(int j=0;j<12;j++){
                    float a=j*Mathf.PI/6,b=(j+1)*Mathf.PI/6;
                    var u=(r*Mathf.Cos(a)+f*Mathf.Sin(a))*radius;
                    var v=(r*Mathf.Cos(b)+f*Mathf.Sin(b))*radius;
                    g.Quad(baseOfRing+u,top+u,top+v,baseOfRing+v,j%4==0?0x91c1d7:0x506576);
                    g.Beam(top+u,top+v,.20f,light,6);
                    g.Beam(p+u*.82f,baseOfRing+u,.19f,metal,5);
                    g.Triangle(top,top+v,top+u,metal);
                }break;
            }
            case 1:{
                // A copper-framed sawtooth parapet catches the low skyline silhouette.
                float cap=Mathf.Clamp(h*.12f,7,18),span=w*.72f,deep=d*.66f;
                var b=p-r*span*.5f;
                for(int j=0;j<5;j++){
                    float k=j*.25f;
                    var foot=b+r*(span*k);var head=foot+up*(5+cap*(1-k));
                    g.Box((foot+head)*.5f,1.05f,(head-foot).y,deep,metal,f);
                    var a=head-f*(deep*.5f+.1f);var v=head+f*(deep*.5f+.1f);
                    g.Beam(a,v,.18f,light,5);
                    g.Beam(foot-f*(deep*.5f+.10f),a,.18f,light,5);
                }break;
            }
            default:{
                // Split lanterns leave an open gap above the plant floor; only
                // their lateral end is lit so separate buildings keep dark sides.
                float cap=Mathf.Clamp(h*.115f,7.5f,17);
                for(int s=-1;s<=1;s+=2){
                    var e=p+r*(s*w*.29f);
                    g.Box(e+up*cap*.51f,w*.18f,cap,d*.55f,metal,f);
                    CrownLamps(g,e+up*cap*1.02f,f,w*.19f,d*.56f,.30f,light);
                    var leading=e+r*(s*w*.095f)-f*(d*.286f);
                    g.Beam(leading+up*1.5f,leading+up*cap,.19f,light,6);
                }
                g.Box(p+up*cap*.73f,w*.47f,1.3f,d*.25f,0x86949c,f);
                break;
            }}
            var lounge=p-up*Mathf.Clamp(h*.31f,13,35);
            foreach(int side in new[]{-1,1}){
                var q=lounge+f*side*(d*.5f+.18f);
                g.Box(q,w*.85f,2.4f,.42f,metal,f);
                for(int j=0;j<6;j++){
                    var pane=q+r*((j-2.5f)*w*.13f)+f*(side*.23f);
                    g.Box(pane,w*.103f,1.50f,.05f,j==0 || j==5?light:glazing,f);
                }
            }
        }
        foreach(var pair in blocks)pair.Value.Save(path,$"Skyline lanterns {pair.Key.x} {pair.Key.y}",parent,city);
        Debug.Log($"Marina skyline: {placed.Count} secondary viewing galleries, sawtooth parapets and split lanterns.");
    }

    static BoxCollider Select(Circuit course,int station,List<BoxCollider> candidates,List<Vector3> selected) {
        var marker=course.gates[station];
        var eye=marker.position-marker.forward*42+up*2.2f;
        float best=0;BoxCollider winner=null;
        foreach(var candidate in candidates) {
            var b=candidate.bounds;var direction=b.center-eye;direction.y=0;
            float distance=direction.magnitude;
            if(distance<62 || distance>1150 || selected.Exists(p=>(p-b.center).sqrMagnitude<95*95))continue;
            float front=Vector3.Dot(marker.forward,direction/distance);
            if(front<.57f)continue;
            var aim=b.center+up*b.extents.y*.87f;
            var sight=new Ray(eye,(aim-eye).normalized);
            float range=Vector3.Distance(aim,eye);
            bool covered=false;
            foreach(var other in candidates) {
                if(other==candidate)continue;
                if(other.bounds.IntersectRay(sight,out var t) && t>0 && t<range-6){covered=true;break;}
            }
            if(covered)continue;
            float score=front*front*front*(b.size.y/(distance+110))*(1+Mathf.Clamp01(b.size.y/110));
            if(score<best)continue;
            best=score;winner=candidate;
        }
        return winner;
    }

    internal static void Build(Circuit course,Transform parent,string path,Material city,Material glass) {
        var candidates=new List<BoxCollider>();
        foreach(var c in course.GetComponentsInChildren<BoxCollider>())
            if(c.name=="Building footprint" && c.size.y>36)candidates.Add(c);
        var selected=new List<Vector3>();
        for(int i=0;i<views.Length;i++) {
            var c=Select(course,views[i],candidates,selected);
            if(!c)continue;
            var b=c.bounds;selected.Add(b.center);
            var p=new Vector3(b.center.x,b.min.y,b.center.z);
            var f=c.transform.forward;var r=c.transform.right;
            float w=c.size.x+.94f,d=c.size.z+.94f,h=c.size.y;
            var trim=new MarinaGeometry();var windows=new MarinaGeometry();
            int shell=facades[i%facades.Length],halo=crowns[i%3];
            float podium=Mathf.Clamp(h*.16f,7.4f,14);
            // The existing tower remains the core. A wider public podium and
            // a second, inset upper volume change the silhouette at both ends.
            MarinaCityForms.Shell(windows,p,f,w+3.2f,d+3.2f,podium,0x888489,0x53616b,2);
            trim.Box(p+up*podium,w+3.75f,.42f,d+3.75f,0xaab2b0,f);
            MarinaCityForms.Shell(windows,p+up*(podium+.22f),f,w,d,h-podium,shell,0x515963,1);
            int fins=i%2==0?5:3;
            for(int j=0;j<fins;j++) {
                float lateral=(j/(float)(fins-1)-.5f)*(w-.55f);
                foreach(int side in new[]{-1,1}){
                    var q=p+r*lateral+f*side*(d*.5f+.07f);
                    trim.Box(q+up*((h+podium)*.5f),.32f,h-podium,.48f,0x768492,f);
                }
            }
            float belt=Mathf.Floor(h*.57f/3.5f)*3.5f;
            trim.Box(p+up*belt,w+.56f,2.8f,d+.56f,0x283844,f);
            for(int l=0;l<5;l++)
                trim.Box(p+up*(belt-1.12f+l*.54f),w+.7f,.12f,d+.7f,0x738289,f);
            float topH=Mathf.Clamp(h*.16f,6.4f,22);
            var terrace=p+up*(h+.5f);
            if(i%3==0) {
                // A lit skybridge unites two separate service crowns.
                for(int s=-1;s<=1;s+=2) {
                    var q=terrace+r*(s*w*.27f);
                    MarinaCityForms.Shell(windows,q,f,w*.31f,d*.64f,topH,shell,0x737d82,1);
                    CrownLamps(trim,q+up*topH,f,w*.32f,d*.65f,.34f,halo);
                }
                trim.Box(terrace+up*topH*.74f,w*.54f,2.8f,d*.28f,0x788a94,f);
            } else if(i%3==1){
                // Successive setbacks and diagonal crown braces read on the skyline.
                MarinaCityForms.Shell(windows,terrace-r*w*.08f,f,w*.74f,d*.70f,topH*.65f,shell,0x707879,1);
                var lantern=terrace-r*w*.18f+up*topH*.65f;
                MarinaCityForms.Shell(windows,lantern,f,w*.43f,d*.53f,topH*.46f,0x53808a,0x899797,1);
                for(int s=-1;s<=1;s+=2) {
                    var low=lantern+r*(w*.22f)+f*(s*d*.24f);
                    var tip=lantern-r*(w*.22f)+f*(s*d*.24f)+up*topH*.84f;
                    trim.Beam(low,tip,.23f,halo,5);
                    trim.Beam(lantern-r*(w*.22f)+f*(s*d*.24f),tip,.29f,0x81919a,5);
                }
            } else {
                // An offset roof lantern floats above a plant floor with open vertical fins.
                var lantern=terrace+up*topH*.45f;
                trim.Box(terrace+up*topH*.23f,w*.60f,topH*.46f,d*.53f,0x313e4a,f);
                for(int j=0;j<9;j++){
                    var q=terrace+r*((j/8f-.5f)*w*.82f)-f*d*.34f;
                    trim.Box(q+up*topH*.22f,.26f,topH*.44f,.8f,0x93a3ae,f);
                }
                MarinaCityForms.Shell(windows,lantern,f,w*.84f,d*.69f,topH*.29f,0x51828b,0x566a76,1);
                CrownLamps(trim,lantern+up*topH*.30f,f,w*.87f,d*.72f,.32f,halo);
            }
            // The higher roof marker and sky lobby share one family, connecting
            // the feature seen in the distance with the lower city when passing.
            var highCorner=p-r*w*.50f-f*d*.50f;
            trim.Beam(highCorner+up*(belt+2),highCorner+up*(h-1),.23f,halo,6);
            CrownLamps(trim,p+up*(belt+1.53f),f,w+.70f,d+.70f,.28f,halo);
            string label="Skyline view "+views[i]+" ";
            trim.Save(path,label+"crown and plant floors",parent,city);
            windows.Save(path,label+"curtain wall and podium",parent,glass);
        }
        SecondaryTowers(candidates,selected,parent,path,city);
        BakeRoofLights(course,parent,path);
        Debug.Log($"Marina skyline: {selected.Count} towers visible across {views.Length} approach sightlines.");
    }
}
}

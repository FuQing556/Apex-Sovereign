using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Apex.Editor {
public static class MarinaPatrolBake {
    const string ScenePath="Assets/_Project/Scenes/MarinaBay.unity";
    const string Folder="Assets/_Project/Tracks/MarinaBay/";
    const string Group="Broadcast air patrol";
    static readonly string[] Names={"Paddock and hotel roofs","Arcades and inland square","Civic blocks and river crossing","Marina quay and grandstand"};

    [DrawGizmo(GizmoType.Selected)]
    static void DrawRoute(MarinaBroadcastDrone drone,GizmoType gizmo){
        var flight=drone.route;
        if(!flight || flight.points==null || flight.points.Length<2)return;
        var course=drone.GetComponentInParent<Circuit>();if(!course)return;
        var previous=Gizmos.matrix;var colour=Gizmos.color;
        Gizmos.matrix=course.transform.localToWorldMatrix;Gizmos.color=new Color(.18f,.88f,1,.80f);
        var points=flight.points;
        for(int i=0;i<points.Length;i++)Gizmos.DrawLine(points[i],points[(i+1)%points.Length]);
        Gizmos.matrix=previous;Gizmos.color=colour;
    }

    [MenuItem("Apex/Maps/Bake Marina broadcast patrols")]
    public static void BakeSavedScene(){
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Bake patrols in Edit Mode.");
        var original=SceneManager.GetActiveScene();var scene=SceneManager.GetSceneByPath(ScenePath);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        try{
            SceneManager.SetActiveScene(scene);
            var c=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Circuit>()).Single();
            Install(c);EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save Marina patrols.");
            AssetDatabase.SaveAssets();
        }finally{
            if(original.isLoaded)SceneManager.SetActiveScene(original);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }

    static T Asset<T>(string name) where T:ScriptableObject {
        var path=Folder+name+".asset";var asset=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!asset){asset=ScriptableObject.CreateInstance<T>();asset.name=name;AssetDatabase.CreateAsset(asset,path);}
        return asset;
    }

    public static void Install(Circuit course){
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Broadcast quadcopter.asset");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"City night.mat");
        if(!mesh || !material)throw new InvalidOperationException("The Marina quadcopter airframe or its material is missing.");
        var air=Survey(course);
        var fleet=course.transform.Find(Group);
        if(!fleet){fleet=new GameObject(Group).transform;fleet.SetParent(course.transform,false);}
        var legacy=course.GetComponentsInChildren<MarinaBroadcastDrone>(true).Where(d=>d.transform.parent!=fleet).ToArray();
        int reused=0;
        var line=course.mapCenterline;
        float[][] phases={new[]{.035f,.354f,.704f},new[]{.109f,.444f,.787f},new[]{.232f,.542f,.897f},new[]{.153f,.493f,.810f}};
        for(int i=0;i<Names.Length;i++){
            var route=Asset<MarinaPatrolRoute>("Patrol - "+Names[i]);
            route.airspace=air;route.points=FlightLine(Knots(line,air,i),air);
            EditorUtility.SetDirty(route);
            for(int unit=0;unit<3;unit++){
                string callSign=$"{Names[i]} {unit+1}";
                var node=fleet.Find(callSign);
                if(!node){
                    node=reused<legacy.Length?legacy[reused++].transform:new GameObject(callSign).transform;
                    node.name=callSign;node.SetParent(fleet,false);
                }
                if(!node.TryGetComponent<MeshFilter>(out var filter))filter=node.gameObject.AddComponent<MeshFilter>();
                if(!node.TryGetComponent<MeshRenderer>(out var renderer))renderer=node.gameObject.AddComponent<MeshRenderer>();
                if(!node.TryGetComponent<MarinaBroadcastDrone>(out var drone))drone=node.gameObject.AddComponent<MarinaBroadcastDrone>();
                filter.sharedMesh=mesh;renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                drone.route=route;drone.routeOffset01=phases[i][unit];drone.cruiseKph=252+i*4+unit*7;
                var points=route.points;float length=0;
                for(int j=0;j<points.Length;j++)length+=Vector3.Distance(points[j],points[(j+1)%points.Length]);
                float remaining=length*drone.routeOffset01;
                for(int j=0;j<points.Length;j++){
                    var a=points[j];var b=points[(j+1)%points.Length];float edge=Vector3.Distance(a,b);
                    if(remaining>edge){remaining-=edge;continue;}
                    node.localPosition=Vector3.Lerp(a,b,remaining/edge);node.localRotation=Quaternion.LookRotation(b-a);break;
                }
            }
        }
        for(int i=reused;i<legacy.Length;i++)Object.DestroyImmediate(legacy[i].gameObject);
    }

    // Low knots cross the carriageway. Each district loop returns via a second
    // street, the river or a high roof crossing, independent of the race line.
    static Vector3[] Knots(Vector3[] line,MarinaPatrolAirspace air,int route) {
        Vector3 Road(int i,float right,float y){
            var travel=MarinaStreets.Forward(line,i);
            return line[i]+Vector3.Cross(Vector3.up,travel)*right+Vector3.up*y;
        }
        Vector3 Street(float x,float y,float z){
            var p=new Vector3(x,y,z);var best=p;float cost=float.MaxValue;
            for(int a=-5;a<=5;a++)for(int b=-5;b<=5;b++){
                var q=p+new Vector3(6*a,0,6*b);
                float rise=Mathf.Max(0,Height(air,q)+7-y);
                float score=rise+Mathf.Sqrt(a*a+b*b)*2f;
                if(score<cost){best=q;cost=score;}
            }
            return best;
        }
        return route switch{
            0=>new[]{Road(1515,-8,25),Road(1578,9,19),Road(54,-9,19),Road(104,8,23),
                Road(148,-7,24),Road(207,8,21),Road(265,-9,20),Street(540,25,92),
                new Vector3(588,52,14),Street(689,23,-25),Street(701,28,-141),Road(1483,25,36)},
            1=>new[]{Road(298,-9,23),Road(369,8,20),Road(435,-9,21),Road(505,10,19),
                Road(579,-7,24),Road(647,9,23),Street(-272,24,36),
                // These points follow the surveyed interior avenue: the
                // two office rows rise well above the aircraft on both sides.
                new Vector3(-157,22,-18),new Vector3(-80,19,-18),new Vector3(5,19,-18),
                new Vector3(83,22,-18),Street(159,23,-54),new Vector3(315,51,-66),Street(457,29,-55)},
            2=>new[]{Road(661,-8,22),Road(737,7,19),Road(810,-9,21),Road(870,9,24),
                Road(929,-8,22),Road(995,7,24),Road(1053,-11,24),Street(-337,27,-209),
                new Vector3(-420,57,-156),Street(-508,23,-80),Street(-452,26,3),new Vector3(-390,42,75)},
            _=>new[]{Road(1065,8,24),Road(1137,-8,22),Road(1203,10,18),Road(1273,-11,20),
                Road(1350,7,23),Road(1420,-7,20),Road(1502,10,27),Street(693,34,-353),
                new Vector3(510,51,-347),Street(317,23,-332),Street(101,20,-323),
                Street(-55,25,-282),new Vector3(-187,40,-273)}
        };
    }

    static Vector3[] FlightLine(Vector3[] knots,MarinaPatrolAirspace air){
        var raw=new List<Vector3>();int n=knots.Length;
        for(int i=0;i<n;i++){
            var a=knots[(i+n-1)%n];var b=knots[i];var c=knots[(i+1)%n];var d=knots[(i+2)%n];
            int count=Mathf.Max(8,Mathf.CeilToInt(Vector3.Distance(b,c)/3.5f));
            for(int j=0;j<count;j++){
                float t=(float)j/count,u=t*t,v=u*t;
                var p=(2*v-3*u+1)*b+(v-2*u+t)*(c-a)*.38f+(-2*v+3*u)*c+(v-u)*(d-b)*.38f;
                p.y=Mathf.Max(p.y,Height(air,p)+7.5f);raw.Add(p);
            }
        }
        // Allow at most 0.55 m of ascent per metre travelled in plan. Spread a
        // roof clearance back through the loop so an aircraft climbs before it.
        int total=raw.Count;
        void RaiseFrom(int i,int source){
            var p=raw[i];var q=raw[source];float dx=q.x-p.x,dz=q.z-p.z;
            p.y=Mathf.Max(p.y,q.y-Mathf.Sqrt(dx*dx+dz*dz)*.55f);raw[i]=p;
        }
        for(int k=0;k<total*2;k++){int i=k%total;RaiseFrom(i,(i+total-1)%total);}
        for(int k=total*2-1;k>=0;k--){int i=k%total;RaiseFrom(i,(i+1)%total);}
        // Smooth the height envelope while keeping the seven-metre roof margin.
        var result=raw.ToArray();
        for(int i=0;i<total;i++){
            float sum=0,weight=0;
            for(int j=-4;j<=4;j++){float w=5-Mathf.Abs(j);sum+=w*raw[(i+j+total)%total].y;weight+=w;}
            result[i].y=Mathf.Max(raw[i].y,sum/weight);
        }
        return result;
    }

    static float Height(MarinaPatrolAirspace air,Vector3 p){
        int x=Mathf.FloorToInt(p.x/MarinaPatrolAirspace.Cell),z=Mathf.FloorToInt(p.z/MarinaPatrolAirspace.Cell);
        float height=0;
        for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)height=Mathf.Max(height,air.Roof(x+i,z+j));
        return height;
    }

    static MarinaPatrolAirspace Survey(Circuit course){
        const float cell=MarinaPatrolAirspace.Cell;
        var air=Asset<MarinaPatrolAirspace>("Patrol - city airspace");var line=course.mapCenterline;
        var bounds=new Bounds(line[0],Vector3.zero);foreach(var p in line)bounds.Encapsulate(p);bounds.Expand(480);
        air.minX=Mathf.FloorToInt(bounds.min.x/cell);air.minZ=Mathf.FloorToInt(bounds.min.z/cell);
        air.columns=Mathf.CeilToInt(bounds.max.x/cell)-air.minX+1;
        int rows=Mathf.CeilToInt(bounds.max.z/cell)-air.minZ+1;
        air.skyline=new byte[air.columns*rows];
        var verts=new List<Vector3>();var indices=new List<int>();
        foreach(var filter in course.GetComponentsInChildren<MeshFilter>()){
            var mesh=filter.sharedMesh;var renderer=filter.GetComponent<MeshRenderer>();
            if(!mesh || !renderer || !renderer.enabled || renderer.bounds.max.y<7 || filter.GetComponent<MarinaBroadcastDrone>())continue;
            var materials=renderer.sharedMaterials;
            var matrix=course.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            mesh.GetVertices(verts);
            for(int k=0;k<verts.Count;k++)verts[k]=matrix.MultiplyPoint3x4(verts[k]);
            for(int sub=0;sub<mesh.subMeshCount;sub++){
                var mat=materials.Length==0?null:materials[Mathf.Min(sub,materials.Length-1)];
                if(!mat || mat.renderQueue>=3000 || mat.shader.name.Contains("Light Shaft") || mesh.GetTopology(sub)!=MeshTopology.Triangles)continue;
                mesh.GetTriangles(indices,sub);
                for(int k=0;k<indices.Count;k+=3)RoofTriangle(air,rows,verts[indices[k]],verts[indices[k+1]],verts[indices[k+2]]);
            }
        }
        EditorUtility.SetDirty(air);return air;
    }

    static void RoofTriangle(MarinaPatrolAirspace air,int rows,Vector3 a,Vector3 b,Vector3 c){
        const float cell=MarinaPatrolAirspace.Cell;
        float h=Mathf.Max(a.y,Mathf.Max(b.y,c.y));if(h<7)return;
        var pa=new Vector2(a.x,a.z)/cell;var pb=new Vector2(b.x,b.z)/cell;var pc=new Vector2(c.x,c.z)/cell;
        if(Cross(pb-pa,pc-pa)<0){var tmp=pb;pb=pc;pc=tmp;}
        var ab=pb-pa;var bc=pc-pb;var ca=pa-pc;
        float slackAB=Slack(ab),slackBC=Slack(bc),slackCA=Slack(ca);
        int minX=Mathf.Max(air.minX,Mathf.FloorToInt(Mathf.Min(pa.x,Mathf.Min(pb.x,pc.x))));
        int maxX=Mathf.Min(air.minX+air.columns-1,Mathf.FloorToInt(Mathf.Max(pa.x,Mathf.Max(pb.x,pc.x))));
        int minZ=Mathf.Max(air.minZ,Mathf.FloorToInt(Mathf.Min(pa.y,Mathf.Min(pb.y,pc.y))));
        int maxZ=Mathf.Min(air.minZ+rows-1,Mathf.FloorToInt(Mathf.Max(pa.y,Mathf.Max(pb.y,pc.y))));
        byte ceil=(byte)Mathf.Clamp(Mathf.CeilToInt(h*.5f),1,255);
        for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++){
            int at=(z-air.minZ)*air.columns+x-air.minX;if(air.skyline[at]>=ceil)continue;
            var p=new Vector2(x+.5f,z+.5f);
            if(Cross(ab,p-pa)>=slackAB && Cross(bc,p-pb)>=slackBC && Cross(ca,p-pc)>=slackCA)air.skyline[at]=ceil;
        }
    }
    static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
    static float Slack(Vector2 edge)=>-.5f*(Mathf.Abs(edge.x)+Mathf.Abs(edge.y))-.0001f;
}
}

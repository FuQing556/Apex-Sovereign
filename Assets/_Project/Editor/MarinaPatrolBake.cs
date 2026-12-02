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

    [MenuItem("Apex/Maps/Bake Marina patrol optical surfaces")]
    public static void BakeOpticalReceivers(){
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Bake patrol optics in Edit Mode.");
        var scene=SceneManager.GetSceneByPath(ScenePath);bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        try{
            var course=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Circuit>()).Single();
            var air=AssetDatabase.LoadAssetAtPath<MarinaPatrolAirspace>(Folder+"Patrol - city airspace.asset");
            MarinaPatrolOcclusionBake.Store(course,air);
            AssetDatabase.SaveAssetIfDirty(air);
        }finally{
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
        float[][] phases={new[]{.035f,.354f,.704f},new[]{.109f,.444f,.787f},new[]{.232f,.542f,.897f},new[]{.153f,.493f,.810f}};
        for(int i=0;i<Names.Length;i++){
            for(int unit=0;unit<3;unit++){
                var plan=Plans[i*3+unit];
                var route=BakeRoute(plan,air);
                string callSign=$"{(char)('A'+i)}{unit+1} - {plan.name}";
                var node=fleet.Find(callSign);
                if(!node)node=fleet.Find($"{Names[i]} {unit+1}");
                if(!node){
                    node=reused<legacy.Length?legacy[reused++].transform:new GameObject(callSign).transform;
                    node.SetParent(fleet,false);
                }
                node.name=callSign;
                if(!node.TryGetComponent<MeshFilter>(out var filter))filter=node.gameObject.AddComponent<MeshFilter>();
                if(!node.TryGetComponent<MeshRenderer>(out var renderer))renderer=node.gameObject.AddComponent<MeshRenderer>();
                if(!node.TryGetComponent<MarinaBroadcastDrone>(out var drone))drone=node.gameObject.AddComponent<MarinaBroadcastDrone>();
                filter.sharedMesh=mesh;renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                drone.route=route;drone.routeOffset01=phases[i][unit];drone.cruiseKph=252+i*4+unit*7;
                route.Sample(route.LengthMetres*drone.routeOffset01,out var position,out var heading);
                node.SetLocalPositionAndRotation(position,Quaternion.LookRotation(heading));
            }
        }
        for(int i=reused;i<legacy.Length;i++)Object.DestroyImmediate(legacy[i].gameObject);
    }

    [MenuItem("Apex/Maps/Rebake Marina flight paths only")]
    public static void BakeSavedRoutes(){
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Bake patrols in Edit Mode.");
        var air=AssetDatabase.LoadAssetAtPath<MarinaPatrolAirspace>(Folder+"Patrol - city airspace.asset");
        if(!air)throw new InvalidOperationException("Bake the Marina airspace before its flight paths.");
        foreach(var plan in Plans)AssetDatabase.SaveAssetIfDirty(BakeRoute(plan,air));
    }

    readonly struct FlightPlan {
        public readonly string name;
        public readonly float altitudeOffset;
        public readonly Vector3[] waypoints;
        public FlightPlan(string name,float altitudeOffset,params Vector3[] waypoints){
            this.name=name;
            this.altitudeOffset=altitudeOffset;
            this.waypoints=waypoints;
        }
    }

    static MarinaPatrolRoute BakeRoute(FlightPlan plan,MarinaPatrolAirspace air){
        var route=Asset<MarinaPatrolRoute>("Patrol - "+plan.name);
        route.airspace=air;
        route.points=FlightLine(plan.waypoints,air);
        // Give intersecting flight paths separate altitudes, including at the
        // roof envelope where their nominal altitudes might otherwise coincide.
        for(int i=0;i<route.points.Length;i++)route.points[i].y+=plan.altitudeOffset;
        EditorUtility.SetDirty(route);
        return route;
    }

    // Three separate routes for each district. Coordinates are metres from the
    // Marina origin; their heights are raised over the surveyed roof envelope.
    static readonly FlightPlan[] Plans={
        // Paddock and hotel roofs.
        new("Paddock and hotel roofs", 0,
            new(470, 30, -65), new(625, 36, -105), new(718, 31, -35),
            new(903, 26, -35), new(995, 39, 50), new(978, 59, 155),
            new(885, 43, 205), new(724, 31, 181), new(706, 36, 93),
            new(694, 29, 37), new(570, 24, -8)),
        new("North tower courts", 0,
            new(410, 35, 288), new(463, 49, 389), new(554, 36, 484),
            new(718, 58, 515), new(859, 51, 450), new(968, 33, 315),
            new(894, 38, 264), new(751, 27, 286), new(701, 25, 354),
            new(625, 35, 340), new(531, 43, 273)),
        new("Eastern quay warehouses", 6,
            new(648, 36, -144), new(735, 29, -111), new(848, 35, -104),
            new(1005, 41, -147), new(1004, 30, -243), new(982, 35, -310),
            new(900, 43, -337), new(824, 29, -308), new(752, 37, -358),
            new(638, 26, -349), new(630, 24, -283), new(632, 31, -209)),
        // Arcades and inland square.
        new("Arcades and inland square", 12,
            new(-207, 23, -18), new(-72, 19, -18), new(90, 21, -18),
            new(190, 24, 18), new(218, 27, 128), new(186, 59, 299),
            new(72, 67, 399), new(-62, 51, 379), new(-127, 38, 300),
            new(-103, 30, 169), new(-120, 23, 81), new(-230, 25, 28)),
        new("North market terraces", 0,
            new(-537, 52, 475), new(-429, 45, 329), new(-305, 34, 281),
            new(-293, 25, 181), new(-216, 25, 116), new(-115, 31, 162),
            new(-33, 44, 270), new(-40, 58, 398), new(-156, 69, 486),
            new(-313, 48, 540), new(-468, 56, 537)),
        new("Gallery blocks and terraces", 0,
            new(34, 27, 54), new(114, 27, 105), new(204, 44, 163),
            new(311, 59, 240), new(425, 49, 270), new(479, 44, 176),
            new(416, 29, 104), new(397, 25, 7), new(332, 32, -76),
            new(253, 49, -104), new(143, 31, -78), new(120, 26, -6)),
        // Civic blocks and river crossing.
        new("Civic blocks and river crossing", 0,
            new(-860, 36, 3), new(-850, 54, 112), new(-769, 37, 194),
            new(-661, 27, 227), new(-598, 25, 132), new(-561, 28, 37),
            new(-460, 44, -27), new(-380, 32, -111), new(-429, 30, -204),
            new(-481, 23, -363), new(-568, 34, -385), new(-601, 32, -302),
            new(-648, 31, -179), new(-774, 24, -92), new(-852, 29, -56)),
        new("West pier and depot blocks", 18,
            new(-925, 27, -167), new(-850, 27, -202), new(-805, 40, -269),
            new(-866, 37, -339), new(-835, 29, -434), new(-713, 40, -477),
            new(-613, 27, -409), new(-577, 25, -293), new(-585, 34, -207),
            new(-678, 29, -177), new(-771, 25, -128), new(-830, 39, -63),
            new(-934, 29, -78)),
        new("Northwest civic roofs", 0,
            new(-900, 44, 370), new(-819, 67, 435), new(-690, 64, 421),
            new(-603, 43, 351), new(-510, 40, 308), new(-393, 32, 262),
            new(-383, 24, 164), new(-423, 26, 71), new(-507, 26, 41),
            new(-542, 28, 115), new(-574, 26, 223), new(-665, 33, 291),
            new(-791, 41, 293)),
        // Marina quay and grandstand.
        new("Marina quay and grandstand", 12,
            new(95, 25, -85), new(236, 37, -38), new(396, 29, -45),
            new(496, 42, -98), new(548, 32, -194), new(585, 25, -322),
            new(650, 33, -415), new(539, 49, -509), new(315, 44, -492),
            new(152, 27, -409), new(89, 20, -324), new(79, 23, -173)),
        new("River mouth and cargo anchorage", 0,
            new(-364, 25, -98), new(-266, 24, -54), new(-169, 41, -80),
            new(-115, 27, -185), new(-6, 24, -267), new(72, 33, -375),
            new(44, 44, -477), new(-57, 33, -489), new(-157, 21, -404),
            new(-254, 25, -364), new(-214, 22, -293), new(-206, 24, -211),
            new(-237, 24, -131)),
        new("Outer harbour and ship channel", 0,
            new(313, 39, -553), new(407, 44, -548), new(567, 45, -529),
            new(679, 34, -464), new(824, 31, -436), new(931, 36, -369),
            new(925, 31, -241), new(845, 37, -166), new(744, 33, -166),
            new(715, 27, -283), new(616, 24, -376), new(466, 32, -409),
            new(334, 40, -456), new(249, 49, -530)),
    };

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
        MarinaPatrolOcclusionBake.Store(course,air);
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

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
public static class MarinaPalmBake {
    const string Folder="Assets/_Project/Tracks/MarinaBay";
    const string ScenePath="Assets/_Project/Scenes/MarinaBay.unity";
    static bool Trunk(Color32 c)=>c.r==0x77 && c.g==0x6a && c.b==0x5c;
    static bool OldLeaf(Color32 c)=>(c.r==0x42 && c.g==0x64 && c.b==0x54)||(c.r==0x34 && c.g==0x4d && c.b==0x47);

    static void Crown(MarinaGeometry g,Vector3 apex,float height,int seed) {
        float extent=Mathf.Clamp(height*.61f,3.6f,6.2f);
        for(int leaf=0;leaf<14;leaf++){
            float elevation=leaf<9?.53f:1.38f;
            float radius=extent*(leaf<9?1f:.74f);
            float angle=(137.508f*leaf+seed*11.39f)*Mathf.Deg2Rad;
            var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var across=Vector3.Cross(Vector3.up,radial);
            float bow=Mathf.Sin(seed+leaf*2.22f)*.28f;
            Vector3 Mid(float t) {
                float y=radius*(elevation*t-(leaf<9?.82f:1.02f)*t*t);
                return apex+radial*radius*t+Vector3.up*y+across*bow*t*t;
            }
            Vector3 Edge(float t,float sign) {
                float spread=radius*.155f*(.30f+.7f*Mathf.Sin(t*Mathf.PI));
                return Mid(t)+across*sign*spread-Vector3.up*(spread*.25f);
            }
            int tint=leaf%3==0?0xb7cfad:leaf%3==1?0x98b797:0xccd7b3;
            const int segments=5;
            for(int j=0;j<segments;j++) {
                float t=(float)j/segments,u=(float)(j+1)/segments;
                g.Quad(Edge(t,-1),Edge(u,-1),Mid(u),Mid(t),tint,new Rect(0,t,.5f,u-t));
                g.Quad(Mid(t),Mid(u),Edge(u,1),Edge(t,1),tint,new Rect(.5f,t,.5f,u-t));
            }
        }
    }
    internal static void Install(Transform root) {
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/Coconut palm pinnae.png");
        if(!texture)throw new InvalidOperationException("Marina palm frond texture is missing.");
        var mat=MarinaBayBuilder.MaterialAt("Coconut palm foliage","Apex/Marina Palm");
        mat.SetTexture("_Leaf",texture);EditorUtility.SetDirty(mat);
        var mesh=root.Find("Street markets boulevards and palms").GetComponent<MeshFilter>().sharedMesh;
        var vertices=mesh.vertices;var ink=mesh.colors32;
        var tris=mesh.triangles;
        var kept=new List<int>(tris.Length);
        for(int i=0;i<tris.Length;i+=3) {
            if(OldLeaf(ink[tris[i]]))continue;
            kept.Add(tris[i]);kept.Add(tris[i+1]);kept.Add(tris[i+2]);
        }
        if(kept.Count!=tris.Length){mesh.SetTriangles(kept,0);EditorUtility.SetDirty(mesh);}
        var old=root.Find("Coconut palms - curved pinnate crowns");
        if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
        var crowns=new GameObject("Coconut palms - curved pinnate crowns").transform;
        crowns.SetParent(root,false);
        var parts=new Dictionary<Vector2Int,MarinaGeometry>();
        int count=0;
        for(int i=0;i+19<vertices.Length;i++) {
            if(!Trunk(ink[i]))continue;
            var top=Vector3.zero;var basePos=Vector3.zero;
            for(int face=0;face<5;face++){
                top+=vertices[i+4*face+3]/5;
                basePos+=vertices[i+4*face]/5;
            }
            var key=new Vector2Int(Mathf.FloorToInt(top.x/300),Mathf.FloorToInt(top.z/300));
            if(!parts.TryGetValue(key,out var group)){group=new MarinaGeometry();parts.Add(key,group);}
            Crown(group,top,(top-basePos).magnitude,count++);
            i+=19;
        }
        if(count==0)throw new InvalidOperationException("No planted Marina palms found.");
        foreach(var group in parts)group.Value.Save(Folder,$"Coconut crowns {group.Key.x} {group.Key.y}",crowns,mat);
        Debug.Log($"Marina Bay: {count} coconut crowns on recorded tree stems.");
    }
    [MenuItem("Apex/Maps/Refresh Marina coconut crowns")]
    public static void Refresh() {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Refresh while in Edit Mode.");
        var previous=SceneManager.GetActiveScene();var existing=SceneManager.GetSceneByPath(ScenePath);
        if(existing.isLoaded && existing.isDirty)throw new InvalidOperationException("Save pending Marina scene edits before refreshing.");
        bool opened=!existing.isLoaded;
        var scene=opened?EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive):existing;
        try {
            SceneManager.SetActiveScene(scene);
            var course=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Circuit>()).Single();
            Install(course.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Failed saving Marina crown meshes.");
            AssetDatabase.SaveAssets();
        }finally{
            if(previous.IsValid() && previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }
}
}

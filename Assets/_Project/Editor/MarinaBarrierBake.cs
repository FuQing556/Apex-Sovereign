using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
public static class MarinaBarrierBake {
    const string Folder="Assets/_Project/Tracks/MarinaBay";
    const string ScenePath="Assets/_Project/Scenes/MarinaBay.unity";

    internal static void Install(Circuit course) {
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/Cast concrete.png");
        if(!texture)throw new InvalidOperationException("Missing Marina barrier concrete texture.");
        var material=MarinaBayBuilder.MaterialAt("Precast crash barrier","Apex/Marina Precast Barrier");
        material.SetTexture("_Concrete",texture);EditorUtility.SetDirty(material);
        var wall=course.transform.Find("Concrete race barriers");
        var mesh=wall.GetComponent<MeshCollider>().sharedMesh;
        wall.GetComponent<MeshRenderer>().sharedMaterial=material;
        int n=course.mapCenterline.Length;
        if(mesh.vertexCount!=n*24)throw new InvalidOperationException("Marina barrier topology no longer matches road sections.");
        var vertices=mesh.vertices;var uv=new Vector2[mesh.vertexCount];
        float ds=MarinaStreets.LapMetres/n;
        // MainRoad emits inside face, cap, back for the left then the right verge.
        for(int i=0;i<n;i++)for(int face=0;face<6;face++)for(int k=0;k<4;k++){
            bool far=k==1 || k==2;
            if(face==0 || face==5)far=!far;
            int index=i*24+face*4+k;
            uv[index]=new Vector2((i+(far?1:0))*ds,vertices[index].y);
        }
        mesh.uv=uv;EditorUtility.SetDirty(mesh);
        MarinaQuayRail.Install(course,mesh,Folder);
        // Earlier baked snapshots have blue, red and teal boxes bolted along nearly
        // the whole wall. Only these exact colours belong to the redundant boxes.
        var street=course.transform.Find("Floodlight gantries fencing and paint").GetComponent<MeshFilter>().sharedMesh;
        var inks=street.colors32;var old=street.triangles;var kept=new List<int>(old.Length);
        for(int i=0;i<old.Length;i+=3) {
            var c=inks[old[i]];int ink=(c.r<<16)|(c.g<<8)|c.b;
            if(ink==0x38576a || ink==0x9c517b || ink==0x386475)continue;
            kept.Add(old[i]);kept.Add(old[i+1]);kept.Add(old[i+2]);
        }
        if(old.Length!=kept.Count){street.SetTriangles(kept,0);EditorUtility.SetDirty(street);}
        Debug.Log($"Marina barriers: {n} original collision sections, {(old.Length-kept.Count)/3} legacy trim triangles removed.");
    }

    [MenuItem("Apex/Maps/Refresh Marina crash barriers")]
    public static void Refresh() {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Refresh Marina barriers in Edit Mode.");
        var previous=SceneManager.GetActiveScene();var existing=SceneManager.GetSceneByPath(ScenePath);
        if(existing.isLoaded && existing.isDirty)throw new InvalidOperationException("Save the Marina scene before refreshing barriers.");
        bool opened=!existing.isLoaded;
        var scene=opened?EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive):existing;
        try{
            SceneManager.SetActiveScene(scene);
            var circuit=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Circuit>()).Single();
            Install(circuit);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save Marina barriers.");
            AssetDatabase.SaveAssets();
        }finally{
            if(previous.IsValid() && previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }
}
}

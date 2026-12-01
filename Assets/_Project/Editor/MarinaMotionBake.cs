using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
public static class MarinaMotionBake {
    internal sealed class WheelBindings {
        readonly Vector3 hub,axle;
        readonly List<(int begin,int end,Vector3 pin,bool rim)> groups=new();
        public WheelBindings(Vector3 hub,Vector3 axle){this.hub=hub;this.axle=axle;}
        public void Rim(int begin,int end)=>groups.Add((begin,end,Vector3.zero,true));
        public void Cabin(int begin,int end,Vector3 pin)=>groups.Add((begin,end,pin,false));
        public void Apply(Mesh mesh){
            var vertices=mesh.vertices;
            var binding=new Vector4[vertices.Length];
            foreach(var group in groups)for(int i=group.begin;i<group.end;i++){
                var arm=(group.rim?vertices[i]:group.pin)-hub;
                arm-=axle*Vector3.Dot(arm,axle);
                binding[i]=new Vector4(arm.x,arm.y,arm.z,group.rim?1:0);
            }
            mesh.SetUVs(3,binding);
            var bounds=mesh.bounds;bounds.Expand(12f);mesh.bounds=bounds;
            EditorUtility.SetDirty(mesh);
        }
    }

    [MenuItem("Apex/Maps/Refresh Marina moving landmarks")]
    public static void Refresh(){
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Refresh Marina landmarks in Edit Mode.");
        const string path="Assets/_Project/Scenes/MarinaBay.unity",folder="Assets/_Project/Tracks/MarinaBay";
        var scene=SceneManager.GetSceneByPath(path);bool opened=!scene.isLoaded;
        if(!opened && scene.isDirty)throw new InvalidOperationException("Save pending Marina scene edits before refreshing landmarks.");
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try{
            var course=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Circuit>()).Single();
            var streets=new MarinaStreets();var river=new MarinaRiver(streets);
            var city=MarinaBayBuilder.MaterialAt("City night","Apex/Marina Night");
            var water=MarinaBayBuilder.MaterialAt("Bay reflections","Apex/Marina Night",2);
            new MarinaWaterfront(streets,river,course.transform,folder,city,water).Flyer();
            new MarinaHarbour(streets,river,course.transform.Find("Race night - streets and harbour"),folder,city).Build();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Failed to save Marina moving landmarks.");
            AssetDatabase.SaveAssets();
        }finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
    }
}
}

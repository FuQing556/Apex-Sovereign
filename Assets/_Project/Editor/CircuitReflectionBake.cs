using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
// Reflections are prefiltered by Unity on import and sampled by the ordinary vehicle materials.
public static class CircuitReflectionBake {
    const string Folder="Assets/_Project/Tracks/CircuitReflections";
    const string Group="Trackside reflection captures";
    static readonly int[] MarinaStations={0,2,5,7,10,14};
    // Arcade and bridge need their own environment. The other six samples cover
    // the longest gaps between timing gates on the 1,600-sample Marina loop.
    static readonly int[] MarinaStreetSamples={349,484,874,993,1143,1227,1307,1387};
    const float MarinaVolumeWidth=448f;
    const float MarinaBlend=32f;
    static readonly int[] RidgeStations={0,9,18,26};

    public static void Bake(){
        BakeMarina();
        BakeTrack("Ridge");
    }
    [MenuItem("Apex/Art/Bake reflections/Marina Bay")]
    public static void BakeMarina()=>BakeTrack("MarinaBay");
    [MenuItem("Apex/Art/Bake reflections/Ridge")]
    public static void BakeRidge()=>BakeTrack("Ridge");
    static void BakeTrack(string track){
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Reflection captures require Edit Mode");
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/_Project/Tracks","CircuitReflections");
        string path="Assets/_Project/Scenes/"+track+".unity";
        var previous=SceneManager.GetActiveScene();var scene=SceneManager.GetSceneByPath(path);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
        try{
            if(scene.isDirty)throw new InvalidOperationException("Save pending edits to "+path+" first");
            SceneManager.SetActiveScene(scene);
            var course=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Circuit>()).Single();
            Install(course,true);
            if(track=="MarinaBay")Debug.Log(ValidateMarinaCoverage(course));
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save "+path);
        }finally{
            if(previous.IsValid() && previous.isLoaded)SceneManager.SetActiveScene(previous);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
        AssetDatabase.SaveAssets();
    }
    internal static string ValidateMarinaCoverage(Circuit course){
        var group=course.transform.Find(Group);
        if(!group)throw new InvalidOperationException("Marina is missing its trackside reflection probes.");
        var probes=group.GetComponentsInChildren<ReflectionProbe>();
        var interiors=probes.Select(probe=>{
            if(!probe.enabled || !probe.customBakedTexture)
                throw new InvalidOperationException("Missing local cubemap at "+probe.name);
            var bounds=probe.bounds;
            bounds.Expand(-2f*probe.blendDistance);
            return bounds;
        }).ToArray();
        var line=course.mapCenterline;
        for(int i=0;i<line.Length;i++)
            if(!interiors.Any(box=>box.Contains(line[i])))
                throw new InvalidOperationException("Marina road outside full-strength local reflections at sample "+i);
        return $"Marina reflection coverage: {probes.Length} local cubes, {line.Length}/{line.Length} centreline samples inside a full-strength volume.";
    }
    // Inspect the source strip before Unity filters the mip chain. A single hot
    // face in the fallback cube used to paint the entire outer bay white.
    internal static void ValidateNightCapture(string file,int size){
        var source=new Texture2D(2,2,TextureFormat.RGBAFloat,false,true);
        try{
            if(!ImageConversion.LoadImage(source,File.ReadAllBytes(file)) || source.width!=size*6 || source.height!=size)
                throw new InvalidDataException("Invalid reflection cube strip: "+file);
            var pixels=source.GetPixels();
            for(int face=0;face<6;face++){
                int hot=0;
                for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                    Color c=pixels[y*source.width+face*size+x];
                    float luminance=.2126f*c.r+.7152f*c.g+.0722f*c.b;
                    if(float.IsNaN(luminance) || float.IsInfinity(luminance))
                        throw new InvalidDataException($"Non-finite reflection in {file}, face {face}.");
                    if(luminance>20f)hot++;
                }
                // Individual lamps may clip, a contiguous street or waterfront must not.
                if(hot>size*size/50)
                    throw new InvalidDataException($"Overexposed Marina reflection in {file}, face {face}: {hot}/{size*size} texels exceed 20 linear luminance.");
            }
        }finally{UnityEngine.Object.DestroyImmediate(source);}
    }
    public static void Install(Circuit course,bool capture=false,string trackName=null){
        string track=trackName??course.gameObject.scene.name;
        bool city=track=="MarinaBay";
        int[] stations=city?MarinaStations:RidgeStations;
        var existing=course.transform.Find(Group);
        if(capture && city && (SceneManager.GetActiveScene()!=course.gameObject.scene ||
            !RenderSettings.skybox || RenderSettings.skybox.shader.name!="Apex/Marina Sky"))
            throw new InvalidOperationException("The active scene must be Marina Bay with its night sky to bake reflections.");
        bool oldGroupActive=existing && existing.gameObject.activeSelf;
        if(existing)existing.gameObject.SetActive(false);
        var root=new GameObject(Group).transform;root.SetParent(course.transform,false);
        var surfaces=course.gameObject.scene.GetRootGameObjects()
            .SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>()).Select(r=>r.gameObject).Distinct().ToArray();
        var flags=surfaces.Select(GameObjectUtility.GetStaticEditorFlags).ToArray();
        var defaultMode=RenderSettings.defaultReflectionMode;
        var defaultTexture=RenderSettings.customReflectionTexture;
        var asyncShaders=ShaderUtil.allowAsyncCompilation;
        var hiddenRenderers=new List<Renderer>();
        var hiddenLights=new List<Light>();
        var hiddenProbes=new List<ReflectionProbe>();
        string scratch=capture && city?AssetDatabase.GenerateUniqueAssetPath(Folder+"/Marina-probe-staging.exr"):null;
        Cubemap firstCapture=null;
        bool complete=false;
        try{
            if(capture){
                ShaderUtil.allowAsyncCompilation=false;
                for(int i=0;i<SceneManager.sceneCount;i++){
                    var scene=SceneManager.GetSceneAt(i);
                    if(!scene.isLoaded || scene==course.gameObject.scene)continue;
                    foreach(var other in scene.GetRootGameObjects()){
                        hiddenRenderers.AddRange(other.GetComponentsInChildren<Renderer>().Where(r=>!r.forceRenderingOff));
                        hiddenLights.AddRange(other.GetComponentsInChildren<Light>().Where(l=>l.enabled));
                        hiddenProbes.AddRange(other.GetComponentsInChildren<ReflectionProbe>().Where(p=>p.enabled));
                    }
                }
                foreach(var r in hiddenRenderers)r.forceRenderingOff=true;
                foreach(var l in hiddenLights)l.enabled=false;
                foreach(var p in hiddenProbes)p.enabled=false;
                // Capture a consistent first bounce. A newly captured district must
                // not illuminate the glass in the next district's capture.
                RenderSettings.defaultReflectionMode=DefaultReflectionMode.Skybox;
                for(int i=0;i<surfaces.Length;i++)
                    GameObjectUtility.SetStaticEditorFlags(surfaces[i],flags[i]|StaticEditorFlags.ReflectionProbeStatic);
                var lights=course.GetComponent<MarinaFloodlights>();
                if(lights)lights.BindLighting();
            }
            void AddProbe(string key,string label,Vector3 location,bool defaultEnvironment=false){
                string file=Folder+"/"+track+"-"+key+".exr";
                if(!capture && !File.Exists(file))return;
                var obj=new GameObject(label);
                obj.transform.SetParent(root,false);
                obj.transform.position=location+Vector3.up*1.8f;
                var probe=obj.AddComponent<ReflectionProbe>();
                probe.hdr=true;probe.resolution=128;probe.nearClipPlane=.3f;
                probe.farClipPlane=city?2000:950;
                probe.clearFlags=ReflectionProbeClearFlags.Skybox;
                probe.intensity=1;probe.boxProjection=city;
                // A broad volume blends into the next district along the carriageway.
                // Keep the driving surface outside the lower blend band as well as
                // the horizontal band; shallow boxes always leaked the pit skybox.
                probe.size=city?new Vector3(MarinaVolumeWidth,100,MarinaVolumeWidth):new Vector3(250,90,250);
                probe.center=Vector3.up*12;probe.blendDistance=city?MarinaBlend:23;
                if(capture){
                    probe.mode=ReflectionProbeMode.Baked;
                    string target=scratch??file;
                    for(int attempt=0;;attempt++){
                        if(!Lightmapping.BakeReflectionProbe(probe,target))throw new IOException("Cube capture failed at "+file);
                        if(!city)break;
                        try{ValidateNightCapture(target,probe.resolution);break;}
                        catch(InvalidDataException e) when(attempt==0){
                            Debug.LogWarning($"Retrying reflection {key}. {e.Message}");
                        }
                    }
                    if(city){
                        if(File.Exists(file))File.Copy(target,file,true);
                        else if(!AssetDatabase.CopyAsset(target,file))throw new IOException("Could not install "+file);
                    }
                    AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceSynchronousImport);
                }
                var cube=AssetDatabase.LoadAssetAtPath<Cubemap>(file);
                if(!cube)throw new IOException("Empty reflection capture at "+file);
                probe.mode=ReflectionProbeMode.Custom;probe.customBakedTexture=cube;
                if(capture)probe.enabled=false;
                if(defaultEnvironment)firstCapture=cube;
            }
            foreach(int gate in stations){
                if(gate<course.gates.Length)
                    AddProbe(gate.ToString("00"),"Gate "+(gate+1),course.gates[gate].position,gate==0);
            }
            if(city){
                var line=course.mapCenterline;
                foreach(int station in MarinaStreetSamples){
                    int index=Mathf.RoundToInt(station*line.Length/1600f)%line.Length;
                    AddProbe("street-"+station,"Street "+station,line[index]);
                }
            }
            complete=true;
        }finally{
            if(capture){
                if(scratch!=null && File.Exists(scratch))AssetDatabase.DeleteAsset(scratch);
                foreach(var r in hiddenRenderers)if(r)r.forceRenderingOff=false;
                foreach(var l in hiddenLights)if(l)l.enabled=true;
                foreach(var p in hiddenProbes)if(p)p.enabled=true;
                ShaderUtil.allowAsyncCompilation=asyncShaders;
                for(int i=0;i<surfaces.Length;i++)GameObjectUtility.SetStaticEditorFlags(surfaces[i],flags[i]);
                foreach(var probe in root.GetComponentsInChildren<ReflectionProbe>())probe.enabled=true;
                RenderSettings.defaultReflectionMode=defaultMode;
                RenderSettings.customReflectionTexture=defaultTexture;
            }
            if(complete){
                if(existing)UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }else{
                UnityEngine.Object.DestroyImmediate(root.gameObject);
                if(existing)existing.gameObject.SetActive(oldGroupActive);
            }
        }
        if(firstCapture){
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture=firstCapture;
        }
    }
}
}

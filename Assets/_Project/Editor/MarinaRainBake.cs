using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Apex.Editor {
public static class MarinaRainBake {
    const string ScenePath="Assets/_Project/Scenes/MarinaBay.unity";
    const string FilePath="Assets/_Project/Tracks/Resources/MarinaRainGround.png";
    [MenuItem("Apex/Maps/Bake Marina rain shelter")]
    public static void Bake(){
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Bake rain shelter in Edit Mode.");
        var original=SceneManager.GetActiveScene();
        var scene=SceneManager.GetSceneByPath(ScenePath);
        bool opened=!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
        try{
            var course=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Circuit>()).Single();
            Bake(course);
        }finally{
            if(original.IsValid() && original.isLoaded)SceneManager.SetActiveScene(original);
            if(opened)EditorSceneManager.CloseScene(scene,true);
        }
    }
    public static void Bake(Circuit course){
        var bounds=MarinaRainMap.SurveyBounds(course.mapCenterline);
        var scene=course.gameObject.scene;var physics=scene.GetPhysicsScene();
        float roadY=course.grid.position.y-.35f;
        var wear=(Texture2D)course.GetComponent<MarinaFloodlights>().roadSurface.GetTexture("_WearSurvey");
        var hits=new RaycastHit[24];var pixels=new Color32[bounds.width*bounds.height];
        Physics.SyncTransforms();
        int roads=0;
        for(int z=0;z<bounds.height;z++)for(int x=0;x<bounds.width;x++){
            var p=new Vector3((bounds.x+x+.5f)*MarinaRainMap.Cell,0,(bounds.y+z+.5f)*MarinaRainMap.Cell);
            var sample=MarinaRainMap.Survey(physics,scene,hits,p,roadY,wear);
            if(sample.b>0)roads++;
            pixels[z*bounds.width+x]=sample;
        }
        if(roads==0)throw new InvalidOperationException("Rain survey did not intersect the driving surface.");
        var texture=new Texture2D(bounds.width,bounds.height,TextureFormat.RGBA32,false,true);
        try{
            texture.SetPixels32(pixels);texture.Apply(false,false);
            File.WriteAllBytes(FilePath,texture.EncodeToPNG());
        }finally{UnityEngine.Object.DestroyImmediate(texture);}
        AssetDatabase.ImportAsset(FilePath,ImportAssetOptions.ForceSynchronousImport);
        var imp=(TextureImporter)AssetImporter.GetAtPath(FilePath);
        imp.isReadable=true;imp.sRGBTexture=false;imp.mipmapEnabled=false;imp.alphaIsTransparency=false;
        imp.npotScale=TextureImporterNPOTScale.None;imp.wrapMode=TextureWrapMode.Clamp;imp.filterMode=FilterMode.Point;
        imp.alphaSource=TextureImporterAlphaSource.FromInput;imp.textureCompression=TextureImporterCompression.Uncompressed;
        var settings=imp.GetDefaultPlatformTextureSettings();settings.maxTextureSize=4096;settings.format=TextureImporterFormat.RGBA32;
        imp.SetPlatformTextureSettings(settings);imp.SaveAndReimport();
        var result=AssetDatabase.LoadAssetAtPath<Texture2D>(FilePath);
        if(!result || result.format!=TextureFormat.RGBA32 || !result.isReadable || result.width!=bounds.width || result.height!=bounds.height)
            throw new InvalidDataException("Unexpected Marina rain survey texture import.");
        Debug.Log($"Marina rain survey {bounds.width}x{bounds.height}, {roads} drivable samples; encoded static landing heights and road moisture.");
    }
}
}

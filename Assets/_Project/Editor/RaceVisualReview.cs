using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace Apex.Editor {
public static class RaceVisualReview {
    public static void BuildCheck()=>Build(true);
    public static void BuildRelease()=>Build(false);
    public static void BakeTrackArt(){
        RidgeRoadWear.Refresh();
        MarinaNightLightingBake.Refresh();
        CircuitReflectionBake.Bake();
    }
    public static void BakeAndBuildCheck(){
        BakeTrackArt();
        var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/MarinaBay.unity");
        var circuit=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Circuit>()).Single();
        UnityEngine.Debug.Log("Marina course validation: "+MarinaBayCheck.Measure(circuit));
        BuildCheck();
    }

    static void Build(bool check){
        var args=Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,"-racePlayer");
        if(index<0 || index+1>=args.Length)throw new ArgumentException("Missing -racePlayer executable path");
        string exe=Path.GetFullPath(args[index+1]);Directory.CreateDirectory(Path.GetDirectoryName(exe));
        var options=new BuildPlayerOptions{
            scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
            target=BuildTarget.StandaloneWindows64,locationPathName=exe,options=BuildOptions.None,
            extraScriptingDefines=check?new[]{"APEX_VISUAL_CHECK"}:Array.Empty<string>()
        };
        string product=PlayerSettings.productName;
        try{
            if(check)PlayerSettings.productName="Apex Visual Review";
            var result=BuildPipeline.BuildPlayer(options);
            if(result.summary.result!=BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed with "+result.summary.totalErrors+" errors");
        }finally{
            if(check)PlayerSettings.productName=product;
        }
    }
}
}

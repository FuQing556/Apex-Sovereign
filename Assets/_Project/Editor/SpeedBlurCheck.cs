using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Apex.Editor {
// Render two co-located cameras inside a running race. Both accumulate motion
// history on separate frame buffers. A private Volume disables only blur on B.
public static class SpeedBlurCheck {
    const int Width=1440, Height=810, Layer=29, Steps=10;
    static string output;
    static RaceSession session;
    static int originalRain;
    static string originalCar;
    static float originalCapture;
    static bool background,hadCar,hadRain;
    static SimulationMode physics;
    static Camera a,b,main;
    static Volume off;
    static GameObject bars;
    static Material black,white;
    static RenderTexture left,right;
    static Texture2D read;
    static int count;

    public static string Begin(string label) {
        if(!Application.isPlaying || session)throw new InvalidOperationException("Start from a fresh Bootstrap Play session.");
        var candidate=Object.FindAnyObjectByType<RaceSession>();
        if(!candidate || candidate.State!=RaceSession.Phase.Lobby || candidate.Online.InRoom || !string.IsNullOrEmpty(candidate.Online.Account))throw new InvalidOperationException("Expected offline garage.");
        output=Path.GetFullPath("Logs/MatchedSpeedBlur/"+label);
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output,"status.txt"),"STARTING");
        session=candidate;
        hadCar=PlayerPrefs.HasKey("Apex.Garage.Car");originalCar=PlayerPrefs.GetString("Apex.Garage.Car");
        hadRain=PlayerPrefs.HasKey("Apex.Marina.Rain");originalRain=PlayerPrefs.GetInt("Apex.Marina.Rain");
        originalCapture=Time.captureDeltaTime;physics=Physics.simulationMode;background=Application.runInBackground;
        if(session.panel.signIn.offline.IsInteractable())session.panel.signIn.offline.onClick.Invoke();
        session.ChooseGarageCar(Array.FindIndex(session.entries,e=>e.spec.competition && !e.spec.frontWheelDrive));
        if(session.RacingGrid)session.ToggleGrid();
        EditorApplication.update+=Pump;EditorApplication.playModeStateChanged+=State;
        Application.runInBackground=true;Time.captureDeltaTime=1f/60;
        count=0;
        session.StartCoroutine(Guard());
        return output;
    }
    static void Pump(){EditorApplication.QueuePlayerLoopUpdate();}
    static void State(PlayModeStateChange s){if(s==PlayModeStateChange.ExitingPlayMode && session)Clean();}
    static IEnumerator Guard(){
        var run=Run();
        while(true){
            bool more=false;Exception failure=null;
            try{more=run.MoveNext();}catch(Exception e){failure=e;}
            if(!more || failure!=null){
                File.WriteAllText(Path.Combine(output,"status.txt"),failure!=null?"FAIL "+failure:"PASS "+count+" same-frame pairs");
                Clean();yield break;
            }
            yield return run.Current;
        }
    }
    static IEnumerator Run(){
        foreach(var map in new[]{"Ridge","MarinaBay"}){
            session.ChooseGarageTrack(Array.FindIndex(session.tracks,t=>t.scene==map));
            MarinaWeather.Selected=MarinaWeather.Mode.Clear;
            session.Primary();
            for(int timeout=0;session.State!=RaceSession.Phase.Driving;timeout++){
                if(timeout>1100)throw new Exception("Timed out entering "+map);yield return null;
            }
            var car=session.Car;
            var course=Object.FindAnyObjectByType<Circuit>();
            main=Camera.main;
            var production=main.GetComponent<SpeedMotionBlur>();
            if(!production)throw new InvalidOperationException("The actual race camera has no blur binding.");
            var line=course.mapCenterline;
            if(map=="Ridge"){
                var road=course.transform.Find("Road and kerbs").GetComponent<MeshFilter>();
                var vertices=road.sharedMesh.vertices;line=new Vector3[vertices.Length/4];
                for(int i=0;i<line.Length;i++)line[i]=road.transform.TransformPoint((vertices[4*i+1]+vertices[4*i+2])*.5f);
            }
            Physics.simulationMode=SimulationMode.Script;
            car.Chassis.interpolation=RigidbodyInterpolation.None;
            CreateCameras();
            foreach(bool rain in map=="Ridge"?new[]{false}:new[]{false,true}){
                MarinaWeather.Selected=rain?MarinaWeather.Mode.RainDetailed:MarinaWeather.Mode.Clear;
                var stations=map=="Ridge"?new[]{36,296}:new[]{55,545};
                foreach(int station in stations){
                    var direction=(line[station+1]-line[station-1]).normalized;
                    var up=Vector3.Cross(direction,Vector3.Cross(Vector3.up,direction)).normalized;
                    var facing=Quaternion.LookRotation(direction,up);
                    foreach(int speed in new[]{120,180}){
                        float step=speed/3.6f/60,weight=session.speedEffectsByKph.Evaluate(speed);
                        float fov=60+session.speedFovGain*weight;
                        foreach(var view in new[]{"control","road","chart"}){
                            if(view=="control" && speed!=180)continue;
                            bool neutral=view=="control", chart=view=="chart";
                            int mask=main.GetUniversalAdditionalCameraData().volumeLayerMask;
                            a.GetUniversalAdditionalCameraData().volumeLayerMask=neutral?mask|(1<<Layer):mask;
                            b.GetUniversalAdditionalCameraData().volumeLayerMask=mask|(1<<Layer);
                            a.fieldOfView=b.fieldOfView=fov;
                            var end=line[station]+up*.4f;
                            bars.SetActive(chart);
                            // At the sample the alternating bars are thirteen metres ahead
                            // and seven metres lateral, beside the road in both scenes.
                            bars.transform.SetPositionAndRotation(end+facing*new Vector3(7,2.1f,9),facing);
                            string key=map+(rain?"Rain":"Dry")+"-"+station+"-"+speed+"-"+view;
                            for(int tick=0;tick<=Steps;tick++){
                                yield return null;
                                var position=end+direction*((tick-Steps)*step);
                                car.Chassis.position=position;car.Chassis.rotation=facing;car.Chassis.linearVelocity=direction*(speed/3.6f);
                                car.transform.SetPositionAndRotation(position,facing);
                                var camPos=position+facing*car.spec.cameraOffset;
                                var camRot=Quaternion.LookRotation(position+direction*car.spec.lookAhead+Vector3.up-camPos);
                                main.transform.SetPositionAndRotation(camPos,camRot);
                                a.transform.SetPositionAndRotation(camPos,camRot);b.transform.SetPositionAndRotation(camPos,camRot);
                                production.SetStrength(weight);
                                Render(a,left);Render(b,right);
                            }
                            Save(key+"-A",left);Save(key+"-B",right);count++;
                            var chartPixel=a.WorldToScreenPoint(bars.transform.position);
                            File.AppendAllText(Path.Combine(output,"captures.tsv"),FormattableString.Invariant($"{key}\t{car.Speed*3.6f:F2}\t{step:F5}\t{fov:F2}\t{weight:F2}\t{chartPixel.x:F1}\t{Height-chartPixel.y:F1}\n"));
                            File.WriteAllText(Path.Combine(output,"status.txt"),key+" "+count);
                        }
                    }
                }
            }
            DestroyCameras();
            Physics.simulationMode=physics;car.Chassis.linearVelocity=Vector3.zero;
            session.Secondary();
            for(int timeout=0;session.State!=RaceSession.Phase.Lobby;timeout++){
                if(timeout>900)throw new Exception("Timed out leaving "+map);yield return null;
            }
        }
    }
    static void CreateCameras(){
        Camera Clone(string name){
            var camera=new GameObject(name).AddComponent<Camera>();camera.CopyFrom(main);camera.enabled=false;camera.aspect=Width/(float)Height;
            EditorUtility.CopySerialized(main.GetUniversalAdditionalCameraData(),camera.GetUniversalAdditionalCameraData());return camera;
        }
        a=Clone("Comparison A");b=Clone("Comparison B");
        left=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        right=new RenderTexture(left.descriptor);left.Create();right.Create();a.targetTexture=left;b.targetTexture=right;
        read=new Texture2D(Width,Height,TextureFormat.RGB24,false);
        off=new GameObject("Control camera blur override").AddComponent<Volume>();off.gameObject.layer=Layer;
        off.priority=600;off.isGlobal=true;off.weight=1;off.profile.Add<MotionBlur>().intensity.Override(0);
        bars=new GameObject("Motion reference");
        black=new Material(Shader.Find("Universal Render Pipeline/Unlit"));black.color=new Color(.04f,.04f,.04f);
        white=new Material(black);white.color=new Color(.8f,.8f,.8f);
        for(int i=0;i<14;i++){
            var bar=GameObject.CreatePrimitive(PrimitiveType.Cube);Object.DestroyImmediate(bar.GetComponent<Collider>());
            bar.transform.SetParent(bars.transform,false);bar.transform.localPosition=new Vector3((i-6.5f)*.13f,0,0);
            bar.transform.localScale=new Vector3(.131f,1.85f,.12f);
            bar.GetComponent<MeshRenderer>().sharedMaterial=i%2==0?white:black;
        }
    }
    static void Render(Camera camera,RenderTexture target){
        var request=new RenderPipeline.StandardRequest{destination=target};
        if(!RenderPipeline.SupportsRenderRequest(camera,request))throw new Exception("URP does not support the requested camera.");
        RenderPipeline.SubmitRenderRequest(camera,request);
    }
    static void Save(string name,RenderTexture rt){
        var old=RenderTexture.active;RenderTexture.active=rt;
        try{read.ReadPixels(new Rect(0,0,Width,Height),0,0,false);read.Apply(false,false);
            File.WriteAllBytes(Path.Combine(output,name+".png"),read.EncodeToPNG());}
        finally{RenderTexture.active=old;}
    }
    static void DestroyCameras(){
        if(a)Object.DestroyImmediate(a.gameObject);if(b)Object.DestroyImmediate(b.gameObject);
        if(off){var profile=off.profile;Object.DestroyImmediate(off.gameObject);Object.DestroyImmediate(profile);}
        if(bars)Object.DestroyImmediate(bars);if(black)Object.DestroyImmediate(black);if(white)Object.DestroyImmediate(white);
        if(left)Object.DestroyImmediate(left);if(right)Object.DestroyImmediate(right);if(read)Object.DestroyImmediate(read);
    }
    static void Clean(){
        DestroyCameras();EditorApplication.update-=Pump;EditorApplication.playModeStateChanged-=State;
        Physics.simulationMode=physics;Time.captureDeltaTime=originalCapture;Application.runInBackground=background;
        if(hadCar)PlayerPrefs.SetString("Apex.Garage.Car",originalCar);else PlayerPrefs.DeleteKey("Apex.Garage.Car");
        if(hadRain)PlayerPrefs.SetInt("Apex.Marina.Rain",originalRain);else PlayerPrefs.DeleteKey("Apex.Marina.Rain");
        PlayerPrefs.Save();session=null;
    }
}
}

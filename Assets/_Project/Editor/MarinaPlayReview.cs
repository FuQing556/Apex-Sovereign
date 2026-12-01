using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Apex.Editor {
[InitializeOnLoad]
public static class MarinaPlayReview {
    const string K="Apex.MarinaPlayReview.";
    const string Bootstrap="Assets/_Project/Scenes/Bootstrap.unity";
    static readonly CultureInfo Culture=CultureInfo.InvariantCulture;
    struct Stop {public int index;public string label;public Stop(int i,string s){index=i;label=s;}}
    static List<Stop> stations;
    static RaceSession session;
    static bool started,focused;
    static bool takingPhoto,finishTaken;
    static double captureStarted;
    static Stop captureStop;
    static int captureSample;
    static EditorWindow gameView;
    static double lastReport;
    static int photoCount;
    static float restoreScale;
    static bool restoreBackground;
    static string Folder=>SessionState.GetString(K+"folder","");
    static bool Running=>SessionState.GetBool(K+"running",false);
    static MarinaPlayReview(){
        EditorApplication.playModeStateChanged+=Change;
        if(Running)EditorApplication.update+=Tick;
        if(SessionState.GetBool(K+"exitPending",false))EditorApplication.update+=ExitFinishedReview;
    }
    [MenuItem("Apex/Checks/Marina Bay/Drive and photograph a timed lap")]
    public static void FromMenu()=>Begin(null,false);
    [MenuItem("Apex/Checks/Marina Bay/Drive and photograph a timed lap",true)]
    static bool CanStart()=>!EditorApplication.isPlayingOrWillChangePlaymode && !Running;
    public static void CommandLine(){
        var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-marinaReviewOutput");
        Begin(at>=0 && at+1<args.Length?args[at+1]:null,true);
    }
    static void Begin(string output,bool autoExit){
        if(!CanStart())throw new InvalidOperationException("Stop Play before beginning a new Marina review.");
        string root=Path.GetFullPath(string.IsNullOrWhiteSpace(output)?"Logs/MarinaPlayReview":output);
        string run=Path.Combine(root,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",Culture));
        Directory.CreateDirectory(run);
        SessionState.SetString(K+"folder",run);SessionState.SetBool(K+"running",true);
        SessionState.SetBool(K+"exit",autoExit);SessionState.SetInt(K+"code",-1);
        SessionState.SetBool(K+"savedPrefs",false);
        SessionState.SetString(K+"startScene",AssetDatabase.GetAssetPath(EditorSceneManagerStartScene()));
        SessionState.SetString(K+"started",DateTime.UtcNow.Ticks.ToString(Culture));
        File.WriteAllText(Path.Combine(run,"frames.tsv"),"frame\ttarget_sample\tactual_sample\trace_s\tspeed_kmh\tx\ty\tz\tgate\tfocused\tsource\n");
        UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Bootstrap);
        Status("STARTING","Entering Bootstrap in Editor Play");
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
    }
    static SceneAsset EditorSceneManagerStartScene()=>UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene;
    static double Wall=>(DateTime.UtcNow-new DateTime(long.Parse(SessionState.GetString(K+"started","0"),Culture),DateTimeKind.Utc)).TotalSeconds;
    static void Status(string stage,string detail){
        string file=Path.Combine(Path.GetDirectoryName(Folder),"status.txt");
        string temporary=file+".tmp";
        File.WriteAllText(temporary,$"{stage}\n{DateTime.Now:O}\n{Folder}\n{detail}\n");
        if(File.Exists(file))File.Replace(temporary,file,null);else File.Move(temporary,file);
    }
    static void Change(PlayModeStateChange mode){
        if(!Running)return;
        if(mode==PlayModeStateChange.ExitingPlayMode){
            if(SessionState.GetInt(K+"code",-1)<0){
                SessionState.SetInt(K+"code",2);SessionState.SetString(K+"summary","Stopped before a timed finish.");
            }
            if(started){Application.runInBackground=restoreBackground;Time.timeScale=restoreScale;}
            RestorePrefs();
        }
        if(mode!=PlayModeStateChange.EnteredEditMode)return;
        UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(K+"startScene",""));
        int code=SessionState.GetInt(K+"code",2);string summary=SessionState.GetString(K+"summary","");
        string end=summary+"\nRestored garage selection, local PB, Play start scene, time scale and background setting.";
        File.WriteAllText(Path.Combine(Folder,"result.txt"),end+Environment.NewLine);
        Status(code==0?"PASS":"FAIL",end);
        SessionState.SetBool(K+"running",false);EditorApplication.update-=Tick;
        if(SessionState.GetBool(K+"exit",false)){
            SessionState.SetBool(K+"exitPending",true);
            EditorApplication.update-=ExitFinishedReview;EditorApplication.update+=ExitFinishedReview;
        }
    }
    static void ExitFinishedReview(){
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        EditorApplication.update-=ExitFinishedReview;SessionState.SetBool(K+"exitPending",false);
        EditorApplication.Exit(SessionState.GetInt(K+"code",2));
    }
    static void StopRun(int code,string message){
        SessionState.SetInt(K+"code",code);SessionState.SetString(K+"summary",message);
        Status(code==0?"FINISHING":"STOPPING",message);
        if(code!=0 && started)MarinaBayCheck.CancelLap();
        EditorApplication.ExitPlaymode();
    }
    static void RememberPrefs(string pb){
        const string car="Apex.Garage.Car";
        SessionState.SetBool(K+"hadCar",PlayerPrefs.HasKey(car));SessionState.SetString(K+"car",PlayerPrefs.GetString(car,""));
        SessionState.SetString(K+"pbKey",pb);SessionState.SetBool(K+"hadPB",PlayerPrefs.HasKey(pb));
        SessionState.SetFloat(K+"pb",PlayerPrefs.GetFloat(pb,0));SessionState.SetBool(K+"savedPrefs",true);
    }
    static void RestorePrefs(){
        if(!SessionState.GetBool(K+"savedPrefs",false))return;
        const string car="Apex.Garage.Car";string pb=SessionState.GetString(K+"pbKey","");
        if(SessionState.GetBool(K+"hadCar",false))PlayerPrefs.SetString(car,SessionState.GetString(K+"car",""));else PlayerPrefs.DeleteKey(car);
        if(SessionState.GetBool(K+"hadPB",false))PlayerPrefs.SetFloat(pb,SessionState.GetFloat(K+"pb",0));else PlayerPrefs.DeleteKey(pb);
        PlayerPrefs.Save();SessionState.SetBool(K+"savedPrefs",false);
    }
    static void Tick(){
        if(!Running || SessionState.GetInt(K+"code",-1)>=0)return;
        try{
            if(Wall>650)throw new TimeoutException("Editor Play review exceeded its wall-clock limit.");
            if(!EditorApplication.isPlaying)return;
            // An offline server reconnect can restore the normal focus policy during a review.
            if(started && !Application.runInBackground)Application.runInBackground=true;
            EditorApplication.QueuePlayerLoopUpdate();if(gameView)gameView.Repaint();
            if(!session)session=Object.FindAnyObjectByType<RaceSession>();
            if(!session)return;
            if(!started){
                if(session.State!=RaceSession.Phase.Lobby || !session.panel.signIn.offline.IsInteractable())return;
                var track=Array.Find(session.tracks,t=>t.scene=="MarinaBay");
                int index=Array.FindIndex(session.entries,c=>c.spec.frontWheelDrive);
                if(track==null || index<0)throw new InvalidOperationException("Missing Marina Bay or touring car.");
                restoreBackground=Application.runInBackground;restoreScale=Time.timeScale;
                RememberPrefs(RaceSession.TrialKey(track.scene,track.routeRevision,session.entries[index].spec.name));
                session.panel.signIn.offline.onClick.Invoke();Application.runInBackground=true;session.ChooseGarageCar(index);
                session.ChooseGarageTrack(Array.IndexOf(session.tracks,track));
                if(!string.IsNullOrEmpty(session.Online.Account))throw new InvalidOperationException("Expected offline session.");
                if(!Application.isBatchMode){
                    gameView=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"),false,null,false);
                    gameView.Show();gameView.Repaint();
                }
                started=true;focused=false;photoCount=0;stations=null;takingPhoto=finishTaken=false;
                MarinaBayCheck.StartLap(3f);Status("LOADING","Offline garage → Lynk 155 → Marina Bay time trial");
            }
            if(takingPhoto){
                if(EditorApplication.timeSinceStartup-captureStarted>2.5)ReadLiveCamera();
                return;
            }
            if(session.State==RaceSession.Phase.Results){
                if(MarinaBayCheck.Result==null || !MarinaBayCheck.Result.StartsWith("Finished",StringComparison.Ordinal))return;
                if(stations==null || photoCount!=stations.Count)throw new InvalidOperationException("Finished with missing driving frames: "+photoCount);
                if(!finishTaken){BeginPhoto(new Stop(-1,"08-Finish"),MarinaBayCheck.CurrentSample);return;}
                StopRun(0,$"{MarinaBayCheck.Result}\nMode=Unity Editor Play, pilot=MarinaBayCheck physical controls, {photoCount} moving frames plus finish. Wall time={Wall:F1}s. Focus observed={focused}.");return;
            }
            if(MarinaBayCheck.Result!=null && MarinaBayCheck.Result.StartsWith("Timed out",StringComparison.Ordinal))throw new TimeoutException(MarinaBayCheck.Result);
            if(session.State!=RaceSession.Phase.Driving || !session.Car)return;
            focused|=Application.isFocused;
            if(stations==null){
                var course=Object.FindAnyObjectByType<Circuit>();
                int sampleAtGate(int gate){
                    var p=course.gates[gate].position;var line=course.mapCenterline;
                    return Enumerable.Range(0,line.Length).OrderBy(i=>(p-line[i]).sqrMagnitude).First();
                }
                stations=new List<Stop>{new(16,"01-Paddock"),new(Mathf.Max(30,sampleAtGate(2)-20),"02-Pit-exit"),
                    new(484,"03-Arcade"),new(954,"04-Bridge-entry"),new(993,"05-Bridge-midspan"),
                    new(1023,"06-Bridge-exit"),new(sampleAtGate(7),"07-Night-market"),new(1198,"09-Riverbank"),
                    new(1216,"10-Waterfront-turn"),new(1250,"11-Seafront"),
                    new(495,"12-Shophouses"),new(1298,"13-Port-service"),new(1184,"14-Passenger-landing"),
                    new(1284,"15-Harbour-sails"),new(1448,"16-Quay-exit"),
                    new(1072,"17-Concert-halls"),new(1376,"18-Observation-wheel"),
                    new(1084,"19-Twin-shells"),new(980,"20-Bridge-lights"),
                    new(188,"21-Rotary-works"),new(408,"22-Tideline"),
                    new(568,"23-Rotor"),new(818,"24-Kingfisher-quay")};
                stations.Sort((a,b)=>a.index.CompareTo(b.index));
            }
            int sample=MarinaBayCheck.CurrentSample;
            if(photoCount<stations.Count){
                var stop=stations[photoCount];int ahead=stop.index-sample;
                Time.timeScale=ahead<8?.45f:ahead<22?1:3;
                if(sample>=stop.index){
                    if(sample-stop.index>5)throw new InvalidOperationException("Missed station "+stop.label+" by "+(sample-stop.index));
                    BeginPhoto(stop,sample);return;
                }
            }
            if(EditorApplication.timeSinceStartup-lastReport>2){
                lastReport=EditorApplication.timeSinceStartup;
                Status("DRIVING",$"{MarinaBayCheck.Result}, sample {sample}, moving photos {photoCount}/{stations.Count}, focused={Application.isFocused}");
            }
        }catch(Exception e){Debug.LogException(e);StopRun(2,e.ToString());}
    }
    static void BeginPhoto(Stop stop,int sample){
        takingPhoto=true;captureStarted=EditorApplication.timeSinceStartup;captureStop=stop;captureSample=sample;
        // Physics remains at the measured station if Unity is waiting for a focused Game view to present.
        Time.timeScale=0;Status("CAPTURING",stop.label+" at sample "+sample);
        if(Application.isBatchMode)ReadLiveCamera();else session.StartCoroutine(ReadPresentedFrame(stop.label));
    }
    static IEnumerator ReadPresentedFrame(string label){
        yield return new WaitForEndOfFrame();
        if(!takingPhoto || captureStop.label!=label)yield break;
        Texture2D pixels=null;
        try{
            pixels=ScreenCapture.CaptureScreenshotAsTexture();
            if(Valid(pixels))SaveFrame(pixels,"Editor Game View / ScreenCapture");
        }catch(Exception e){Debug.LogWarning("Game View capture deferred: "+e.Message);}
        finally{if(pixels)Object.DestroyImmediate(pixels);}
    }
    static bool Valid(Texture2D pixels){
        if(!pixels || pixels.width<640 || pixels.height<300)return false;
        var data=pixels.GetRawTextureData<byte>();int bright=0,dark=0;
        for(int n=0;n<data.Length;n+=291){if(data[n]>100)bright++;if(data[n]<48)dark++;}
        return bright>35 && dark>35;
    }
    static void ReadLiveCamera(){
        var camera=Camera.main;
        if(!camera)throw new IOException("The live race camera is missing.");
        var roots=Object.FindObjectsByType<Canvas>()
            .Where(c=>c.isRootCanvas && c.isActiveAndEnabled && c.renderMode==RenderMode.ScreenSpaceOverlay)
            .Select(c=>(canvas:c,oldCamera:c.worldCamera,plane:c.planeDistance)).ToArray();
        var target=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var previous=RenderTexture.active;var oldTarget=camera.targetTexture;Texture2D pixels=null;
        try{
            camera.targetTexture=target;
            foreach(var entry in roots){
                entry.canvas.renderMode=RenderMode.ScreenSpaceCamera;entry.canvas.worldCamera=camera;
                entry.canvas.planeDistance=camera.nearClipPlane+.05f;
            }
            Canvas.ForceUpdateCanvases();
            var request=new RenderPipeline.StandardRequest{destination=target};
            if(!RenderPipeline.SupportsRenderRequest(camera,request))throw new IOException("URP rejected the live camera render request.");
            RenderPipeline.SubmitRenderRequest(camera,request);
            RenderTexture.active=target;pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);pixels.Apply(false);
            if(!Valid(pixels))throw new IOException("No complete live camera frame at "+captureStop.label);
            SaveFrame(pixels,"Editor Play / live chase camera + current HUD (Game View did not present)");
        }finally{
            foreach(var entry in roots){entry.canvas.worldCamera=entry.oldCamera;entry.canvas.planeDistance=entry.plane;entry.canvas.renderMode=RenderMode.ScreenSpaceOverlay;}
            camera.targetTexture=oldTarget;Canvas.ForceUpdateCanvases();
            RenderTexture.active=previous;if(pixels)Object.DestroyImmediate(pixels);RenderTexture.ReleaseTemporary(target);
        }
    }
    static void SaveFrame(Texture2D pixels,string source){
        string path=Path.Combine(Folder,captureStop.label+".png");
        File.WriteAllBytes(path+".part",pixels.EncodeToPNG());File.Move(path+".part",path);
        var p=session.Car.transform.position;
        File.AppendAllText(Path.Combine(Folder,"frames.tsv"),string.Format(Culture,
            "{0}\t{1}\t{2}\t{3:F3}\t{4:F2}\t{5:F3}\t{6:F3}\t{7:F3}\t{8}\t{9}\t{10}\n",
            captureStop.label,captureStop.index,captureSample,session.RaceTime,session.Car.Speed*3.6f,p.x,p.y,p.z,session.NextCheckpoint,Application.isFocused,source));
        takingPhoto=false;
        if(captureStop.index<0)finishTaken=true;else{photoCount++;Time.timeScale=3;}
    }
}
}

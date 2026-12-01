using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Apex {
// Drive a complete, normally timed race with the shipping physics, traffic, HUD and chase camera.
// Runs only on explicit request. Both cars use the same seed and mixed grid.
public sealed class MarinaLapReview {
    const string CarPref="Apex.Garage.Car", RainPref="Apex.Marina.Rain", PurePref="Apex.Grid.Pure";
    static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
    static MarinaLapReview active;
    readonly RaceSession session;
    readonly bool front;
    readonly string folder;
    readonly bool hadCar,hadRain,hadPure,background;
    readonly string oldCar;
    readonly int oldRain,oldPure,oldCap,oldSync;
    readonly UnityEngine.Random.State oldRandom;
    readonly List<Frame> frames=new(24000);
    readonly SortedSet<int> photoStations=new();
    readonly List<string> photos=new();
    readonly bool photoRun;
    Camera chase;
    int lastRender=-1,lastFrame,startReset,lastStation,photoCount;
    string photoError;
    long previousTicks;
    struct Frame { public float ms,time,station,kph,beta; public int next,pass,hand; public bool drawn; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FromCommandLine(){
        if(Application.isEditor)return;
        var args=Environment.GetCommandLineArgs();
        int test=Array.IndexOf(args,"-marinaLapTest");
        if(test<0)return;
        try{
            int path=Array.IndexOf(args,"-marinaLapOutput");
            string output=path>=0?args[path+1]:Path.Combine(Application.persistentDataPath,"LapReviews",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",Invariant));
            int photos=Array.IndexOf(args,"-marinaLapPhotos");
            Begin(args[test+1],output,photos<0?null:args[photos+1]);
        }catch(Exception error){Debug.LogException(error);Application.Quit(2);}
    }

    public static void Begin(string model,string output,string photoSamples=null){
        bool front=string.Equals(model,"lynk",StringComparison.OrdinalIgnoreCase);
        if(!front && !string.Equals(model,"gr86",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Use gr86 or lynk.");
        if(!Application.isPlaying || active!=null)throw new InvalidOperationException("Start once from Bootstrap Play.");
        var session=UnityEngine.Object.FindAnyObjectByType<RaceSession>();
        if(!session)throw new InvalidOperationException("Bootstrap race session is missing.");
        var review=new MarinaLapReview(session,front,Path.GetFullPath(output),photoSamples);
        Directory.CreateDirectory(review.folder);
        if(File.Exists(Path.Combine(review.folder,review.photoRun?"frames.csv":"photos.csv")))
            throw new InvalidOperationException("Use separate folders for screenshots and performance samples.");
        review.Status("STARTING");
        active=review;
        Application.runInBackground=true;
        Application.quitting+=review.Restore;
        RenderPipelineManager.endCameraRendering+=review.OnRender;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged+=review.PlayChanged;
        UnityEditor.EditorApplication.update+=review.Pump;
#endif
        session.StartCoroutine(review.Run());
    }
    MarinaLapReview(RaceSession session,bool front,string folder,string photoSamples){
        this.session=session;this.front=front;this.folder=folder;
        photoRun=photoSamples!=null;
        if(photoRun)foreach(var field in photoSamples.Split(',')){
            if(!int.TryParse(field,NumberStyles.Integer,Invariant,out int station) || station<0)
                throw new ArgumentException("Photo positions must be non-negative centreline sample indices.");
            photoStations.Add(station);
        }
        hadCar=PlayerPrefs.HasKey(CarPref);oldCar=PlayerPrefs.GetString(CarPref);
        hadRain=PlayerPrefs.HasKey(RainPref);oldRain=PlayerPrefs.GetInt(RainPref);
        hadPure=PlayerPrefs.HasKey(PurePref);oldPure=PlayerPrefs.GetInt(PurePref);
        oldCap=Application.targetFrameRate;oldSync=QualitySettings.vSyncCount;
        background=Application.runInBackground;oldRandom=UnityEngine.Random.state;
    }
    void Status(string message)=>File.WriteAllText(Path.Combine(folder,"status.txt"),message);
    void OnRender(ScriptableRenderContext context,Camera camera){if(camera==chase)lastRender=Time.frameCount;}
#if UNITY_EDITOR
    void PlayChanged(UnityEditor.PlayModeStateChange state){if(state==UnityEditor.PlayModeStateChange.ExitingPlayMode)Restore();}
    void Pump(){if(UnityEditor.EditorApplication.isPlaying)UnityEditor.EditorApplication.QueuePlayerLoopUpdate();}
#endif
    IEnumerator Run(){
        double started=Time.realtimeSinceStartupAsDouble;
        bool launched=false,bound=false;
        while(active==this){
            yield return null;
            try{
                if(Time.realtimeSinceStartupAsDouble-started>420)throw new TimeoutException("Wall time exceeded 420 seconds.");
                if(!Application.runInBackground)Application.runInBackground=true;
                if(!launched){
                    if(session.State!=RaceSession.Phase.Lobby || session.Online==null || !session.panel.signIn.offline.IsInteractable())continue;
                    if(session.Online.InRoom || !string.IsNullOrEmpty(session.Online.Account))throw new InvalidOperationException("Expected an offline garage.");
                    session.panel.signIn.offline.onClick.Invoke();
                    int car=Array.FindIndex(session.entries,e=>e.spec.frontWheelDrive==front && e.spec.competition);
                    int track=Array.FindIndex(session.tracks,t=>t.scene=="MarinaBay");
                    if(car<0 || track<0)throw new InvalidOperationException("Missing requested car or Marina Bay.");
                    session.ChooseGarageCar(car);session.ChooseGarageTrack(track);
                    if(!session.RacingGrid)session.ToggleGrid();
                    if(session.PureGrid)session.ToggleGridRules();
                    UnityEngine.Random.InitState(66281);
                    Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
                    MarinaWeather.Selected=MarinaWeather.Mode.RainDetailed;
                    session.Primary();launched=true;Status("LOADING");continue;
                }
                if(!bound){
                    if(session.State!=RaceSession.Phase.Countdown && session.State!=RaceSession.Phase.Driving)continue;
                    var grid=session.Grid;
                    if(grid==null || grid.entries.Length!=4 || !MarinaWeather.IsRaining)throw new InvalidOperationException("Expected four cars and active rain.");
                    session.Car.Driver=new GridDriver(grid,grid.Player,front?GridRole.Line:GridRole.Drift);
                    chase=Camera.main;startReset=session.Car.ResetGeneration;
                    if(!chase)throw new InvalidOperationException("No chase camera.");
                    if(photoRun && photoStations.Max>=grid.course.mapCenterline.Length)
                        throw new ArgumentException("A photo index exceeds the course centreline.");
                    lastStation=CurrentStation();
                    bound=true;Status("DRIVING");continue;
                }
                if(photoError!=null)throw new IOException(photoError);
                if(session.Grid.Player.Finished){
                    if(photoRun && photoCount!=photos.Count)continue;
                    End(true,null);continue;
                }
                if(session.State==RaceSession.Phase.Results || session.RaceTime>250)throw new InvalidOperationException("Driver did not clear all gates before timeout.");
                if(session.State!=RaceSession.Phase.Driving)continue;
                long now=Stopwatch.GetTimestamp();
                if(previousTicks!=0){
                    var player=session.Grid.Player;var car=session.Car;
                    frames.Add(new Frame{ms=(float)((now-previousTicks)*1000d/Stopwatch.Frequency),time=session.RaceTime,
                        station=player.station,kph=car.Speed*3.6f,beta=car.SignedDriftAngle,next=player.next,
                        pass=player.passed,hand=car.AppliedCommand.hand>.5f?1:0,drawn=lastRender==lastFrame});
                }
                previousTicks=now;lastFrame=Time.frameCount;
                if(photoRun)SchedulePhotos();
            }catch(Exception error){End(false,error.Message);}
        }
    }
    int CurrentStation(){
        var grid=session.Grid;
        return Mathf.FloorToInt(Mathf.Repeat(grid.Player.station-grid.route.Gate(0),grid.route.length)
            *grid.course.mapCenterline.Length/grid.route.length);
    }
    void SchedulePhotos(){
        int count=session.Grid.course.mapCenterline.Length;
        int current=CurrentStation(),advance=(current-lastStation+count)%count;
        // Reverse and stationary frames must never trigger the far end of the circuit.
        if(advance>0 && advance<count/2 && photoStations.Count>0){
            for(int offset=1;offset<=advance;offset++){
                int target=(lastStation+offset)%count;
                if(!photoStations.Remove(target))continue;
                photoCount++;
                session.StartCoroutine(Photograph(target));
            }
        }
        lastStation=current;
    }
    IEnumerator Photograph(int target){
        yield return new WaitForEndOfFrame();
        Texture2D texture=null;
        try{
            if(lastRender!=Time.frameCount)throw new IOException("Chase camera did not render for screenshot "+target);
            texture=ScreenCapture.CaptureScreenshotAsTexture();
            if(!texture || texture.width<320 || texture.height<200)throw new IOException("Empty Game view for screenshot "+target);
            string name="sample-"+target.ToString("D4",Invariant)+".jpg";
            File.WriteAllBytes(Path.Combine(folder,name),texture.EncodeToJPG(93));
            photos.Add(string.Format(Invariant,"{0},{1},{2},{3:F2},{4:F2},{5:F2},{6},{7},{8}",
                name,target,CurrentStation(),session.RaceTime,session.Car.Speed*3.6f,session.Car.SignedDriftAngle,
                session.Grid.Player.next,texture.width,texture.height));
        }catch(Exception error){photoError=error.Message;}
        finally{if(texture)UnityEngine.Object.Destroy(texture);}
    }
    void End(bool finished,string problem){
        bool passed=false;
        try{
            if(frames.Count==0)throw new InvalidOperationException(problem??"No driving samples.");
            var grid=session.Grid;
            if(!photoRun)using(var output=new StreamWriter(Path.Combine(folder,"frames.csv"))){
                output.WriteLine("frame_ms,race_s,station_m,speed_kmh,slip_deg,next_gate_index,passed_gates,handbrake,rendered");
                foreach(var f in frames)output.WriteLine(string.Format(Invariant,"{0:F3},{1:F3},{2:F2},{3:F2},{4:F2},{5},{6},{7},{8}",f.ms,f.time,f.station,f.kph,f.beta,f.next,f.pass,f.hand,f.drawn?1:0));
            }
            var drawn=frames.Where(f=>f.drawn).ToArray();
            if(drawn.Length<frames.Count*.9f)problem="Chase camera was not rendered for at least 90% of sampled frames.";
            int resets=session.Car.ResetGeneration-startReset;
            if(photoRun && (photoStations.Count!=0 || photos.Count!=photoCount))
                problem=problem??"Some requested photo positions were not reached or captured.";
            passed=finished && grid.Player.passed==grid.course.gates.Length*grid.course.laps && resets==0 && problem==null;
            if(photoRun){
                photos.Insert(0,"file,target_sample,actual_sample,race_s,speed_kmh,slip_deg,next_gate_index,width,height");
                File.WriteAllLines(Path.Combine(folder,"photos.csv"),photos);
                Status(string.Format(Invariant,"{0} {1} | photographic drive | gates {2}/{3}, finished at {4:F2}s, resets {5}, screenshots {6}, camera {7}/{8}. {9}",
                    passed?"PASS":"FAIL",session.Car.spec.name,grid.Player.passed,grid.course.gates.Length*grid.course.laps,
                    finished?grid.Player.finish:session.RaceTime,resets,photos.Count-1,drawn.Length,frames.Count,problem));
                return;
            }
            using(var output=new StreamWriter(Path.Combine(folder,"sectors.csv"))){
                output.WriteLine("next_gate_index,frames,median_ms,p95_ms,p99_ms,max_ms");
                foreach(var sector in drawn.GroupBy(f=>f.next).OrderBy(g=>g.Key))output.WriteLine(sector.Key+","+Distribution(sector));
            }
            float slipSeconds=0,handSeconds=0;
            for(int i=1;i<frames.Count;i++){
                var item=frames[i];float dt=item.time-frames[i-1].time;
                if(item.kph>30 && Mathf.Abs(item.beta)>=12 && Mathf.Abs(item.beta)<50)slipSeconds+=dt;
                if(item.hand!=0)handSeconds+=dt;
            }
            Status(string.Format(Invariant,"{0} {1} | {2} {3}x{4} {5} | mixed four-car detailed rain | gates {6}/{7}, resets {8}, race {9:F2}s, handbrake {10:F2}s, slip 12-50 deg above 30 km/h {11:F2}s, peak {12:F1} km/h | rendered {13}/{14} | frames,median_ms,p95_ms,p99_ms,max_ms: {15}\n{16}",
                passed?"PASS":"FAIL",session.Car.spec.name,Application.platform,Screen.width,Screen.height,SystemInfo.graphicsDeviceName,
                grid.Player.passed,grid.course.gates.Length*grid.course.laps,resets,finished?grid.Player.finish:session.RaceTime,handSeconds,slipSeconds,frames.Max(f=>f.kph),
                drawn.Length,frames.Count,drawn.Length>0?Distribution(drawn):"n/a",problem));
        }catch(Exception error){Status("FAIL "+error.Message);}
        finally{
            Restore();
            if(!Application.isEditor)Application.Quit(passed?0:2);
            else if(session.State!=RaceSession.Phase.Lobby && session.State!=RaceSession.Phase.Loading)session.Secondary();
        }
    }
    static string Distribution(IEnumerable<Frame> values){
        var ms=values.Select(f=>f.ms).OrderBy(v=>v).ToArray();
        float At(float p)=>ms[Mathf.CeilToInt(p*ms.Length)-1];
        return string.Format(Invariant,"{0},{1:F3},{2:F3},{3:F3},{4:F3}",ms.Length,At(.5f),At(.95f),At(.99f),ms[ms.Length-1]);
    }
    void Restore(){
        if(active!=this)return;
        active=null;
        Application.quitting-=Restore;RenderPipelineManager.endCameraRendering-=OnRender;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged-=PlayChanged;
        UnityEditor.EditorApplication.update-=Pump;
#endif
        UnityEngine.Random.state=oldRandom;Application.runInBackground=background;
        QualitySettings.vSyncCount=oldSync;Application.targetFrameRate=oldCap;
        if(hadCar)PlayerPrefs.SetString(CarPref,oldCar);else PlayerPrefs.DeleteKey(CarPref);
        if(hadRain)PlayerPrefs.SetInt(RainPref,oldRain);else PlayerPrefs.DeleteKey(RainPref);
        if(hadPure)PlayerPrefs.SetInt(PurePref,oldPure);else PlayerPrefs.DeleteKey(PurePref);
        PlayerPrefs.Save();
    }
}
}

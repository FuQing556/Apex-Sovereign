using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Apex {
// The normal player only starts this repeatable four-car drive on explicit request.
public sealed class MarinaFrameSample {
    const int WarmFrames=180, Samples=315;
    const string GarageCar="Apex.Garage.Car", Weather="Apex.Marina.Rain";
    static MarinaFrameSample active;
    readonly RaceSession session;
    readonly string folder;
    readonly bool quit,background,hadCar,hadWeather;
    readonly int sync,cap,weather;
    readonly string car;
    readonly float capture;
    readonly UnityEngine.Random.State random;
    struct Sample { public double wall,allocation; public float speed; public int near,collections; }
    readonly Sample[] samples=new Sample[Samples];
    int frames,lastCollections;
    long lastTime,lastBytes;
    static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
    sealed class Throttle : IDriver { public DriveCommand Read()=>new DriveCommand{throttle=1}; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FromCommandLine(){
        if(Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(),"-marinaFrameTest")<0)return;
        Begin(Path.Combine(Application.persistentDataPath,"FrameSamples",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",Invariant)));
    }
    public static string Begin(string output){
        var session=UnityEngine.Object.FindAnyObjectByType<RaceSession>();
        if(!Application.isPlaying || !session || active!=null)throw new InvalidOperationException("Start once from Bootstrap Play.");
        var sample=new MarinaFrameSample(session,Path.GetFullPath(output));active=sample;
        Directory.CreateDirectory(sample.folder);
        sample.Status("STARTING");Application.runInBackground=true;
        Application.quitting+=sample.Restore;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged+=sample.PlayChanged;
        UnityEditor.EditorApplication.update+=sample.Pump;
#endif
        session.StartCoroutine(sample.Run());
        return sample.folder;
    }
#if UNITY_EDITOR
    void Pump(){if(UnityEditor.EditorApplication.isPlaying){Application.runInBackground=true;UnityEditor.EditorApplication.QueuePlayerLoopUpdate();}}
    void PlayChanged(UnityEditor.PlayModeStateChange state){if(state==UnityEditor.PlayModeStateChange.ExitingPlayMode)Restore();}
#endif
    MarinaFrameSample(RaceSession s,string output){
        session=s;folder=output;quit=!Application.isEditor;background=Application.runInBackground;
        sync=QualitySettings.vSyncCount;cap=Application.targetFrameRate;capture=Time.captureDeltaTime;
        random=UnityEngine.Random.state;hadCar=PlayerPrefs.HasKey(GarageCar);car=PlayerPrefs.GetString(GarageCar,"");
        hadWeather=PlayerPrefs.HasKey(Weather);weather=PlayerPrefs.GetInt(Weather,0);
    }
    void Status(string message){File.WriteAllText(Path.Combine(folder,"status.txt"),message);}
    IEnumerator Run(){
        int stage=0;double began=Time.realtimeSinceStartupAsDouble;
        while(active==this){
            yield return null;
            try{
                if(Time.realtimeSinceStartupAsDouble-began>120)throw new TimeoutException("Stage "+stage);
                if(stage==0 && session.Online!=null && session.State==RaceSession.Phase.Lobby && session.panel && session.panel.signIn && session.panel.signIn.offline.IsInteractable()){
                    if(!string.IsNullOrEmpty(session.Online.Account)||session.Online.InRoom)throw new InvalidOperationException("Expected offline garage.");
                    session.panel.signIn.offline.onClick.Invoke();Application.runInBackground=true;
                    QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;Time.captureDeltaTime=1f/60;
                    session.ChooseGarageCar(Array.FindIndex(session.entries,e=>e.spec.frontWheelDrive));
                    session.ChooseGarageTrack(Array.FindIndex(session.tracks,t=>t.scene=="MarinaBay"));
                    if(!session.RacingGrid)session.ToggleGrid();
                    UnityEngine.Random.InitState(66281);MarinaWeather.Selected=MarinaWeather.Mode.RainDetailed;
                    session.Primary();stage=1;Status("LOADING");continue;
                }
                if(stage==1 && session.Grid!=null && (session.State==RaceSession.Phase.Countdown || session.State==RaceSession.Phase.Driving)){
                    session.Car.Driver=new Throttle();stage=2;Status("WARMING");continue;
                }
                if(stage!=2 || session.State!=RaceSession.Phase.Driving)continue;
                frames++;long now=Stopwatch.GetTimestamp();long bytes=GC.GetAllocatedBytesForCurrentThread();int collections=GC.CollectionCount(0);
                int index=frames-WarmFrames;
                if(index==0)Status("MEASURING");
                if(index>=0){
                    int near=0;var pos=session.Car.transform.position;
                    foreach(var entry in session.Grid.entries)if((entry.car.transform.position-pos).sqrMagnitude<64*64)near++;
                    samples[index]=new Sample{wall=(now-lastTime)*1000.0/Stopwatch.Frequency,allocation=bytes-lastBytes,collections=collections-lastCollections,speed=session.Car.Speed*3.6f,near=near};
                }
                lastTime=now;lastBytes=bytes;lastCollections=collections;
                if(index==Samples-1){Write();Restore();if(quit)Application.Quit();else session.Secondary();}
            }catch(Exception e){
                Status("FAIL "+e);Restore();if(quit)Application.Quit(2);
            }
        }
    }
    void Write(){
        var log=new StringBuilder("sample,frame_ms,thread_allocated_bytes,gc0,speed_kmh,nearby_cars\n");
        var wall=new double[Samples];var allocations=new double[Samples];int collections=0;
        for(int i=0;i<Samples;i++){
            var s=samples[i];wall[i]=s.wall;allocations[i]=s.allocation;collections+=s.collections;
            log.AppendFormat(Invariant,"{0},{1:F4},{2},{3},{4:F2},{5}\n",i,s.wall,s.allocation,s.collections,s.speed,s.near);
        }
        File.WriteAllText(Path.Combine(folder,"frames.csv"),log.ToString());
        Array.Sort(wall);Array.Sort(allocations);
        string result=string.Format(Invariant,"PASS {0}x{1}, {2}, {3}. {4} frames; wall median {5:F2} ms; P95 {6:F2} ms; main thread allocations median {7:F0} bytes/frame; GC0 {8}.",Screen.width,Screen.height,SystemInfo.graphicsDeviceName,Application.platform,Samples,wall[Samples/2],wall[Mathf.FloorToInt((Samples-1)*.95f)],allocations[Samples/2],collections);
        Status(result);Debug.Log(result+" "+folder);
    }
    void Restore(){
        if(active!=this)return;active=null;
        Application.quitting-=Restore;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged-=PlayChanged;
        UnityEditor.EditorApplication.update-=Pump;
#endif
        Application.runInBackground=background;Time.captureDeltaTime=capture;QualitySettings.vSyncCount=sync;Application.targetFrameRate=cap;
        UnityEngine.Random.state=random;
        if(hadCar)PlayerPrefs.SetString(GarageCar,car);else PlayerPrefs.DeleteKey(GarageCar);
        if(hadWeather)PlayerPrefs.SetInt(Weather,weather);else PlayerPrefs.DeleteKey(Weather);
        PlayerPrefs.Save();
    }
}
}

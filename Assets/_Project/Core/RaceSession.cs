using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
namespace Apex {
public class RaceSession:MonoBehaviour {
    public string lobbyScene="Lobby",trackScene="Ridge";
    public TrackChoice[] tracks;
    [System.Serializable] public class TrackChoice { public string title,scene; public RoadLayout layout; public int routeRevision; }
    int trackIndex;
    public GridRaceSettings gridSettings=new GridRaceSettings();
    public GridRace Grid{get;private set;}
    public OnlineRace Online {get;private set;}
    Vector3 cameraKick,appliedKick;
    bool competitionMode;
    bool onlineRound;
    const string PureGridKey="Apex.Grid.Pure";
    public bool PureGrid {get;private set;}=true;
    public void ToggleGridRules(){
        if(State!=Phase.Lobby || !RacingGrid)return;
        PureGrid=!PureGrid;
        PlayerPrefs.SetInt(PureGridKey,PureGrid?1:0);PlayerPrefs.Save();
        RefreshGarage();
    }
    int skin;
    public bool RacingGrid=>competitionMode && SelectedCar.competition;
    public void ToggleGrid(){
        if(State!=Phase.Lobby)return;
        competitionMode=!RacingGrid;
        if(competitionMode && !SelectedCar.competition){
            int index=System.Array.FindIndex(entries,e=>e.spec.competition);
            if(index<0){competitionMode=false;return;}
            choice=index;ShowCar();return;
        }
        RefreshGarage();
    }
    public void NextLivery(){
        if(State!=Phase.Lobby || !SelectedCar.competition)return;
        SelectLivery((skin+1)%gridSettings.liveries.Length);
    }
    public int Skin=>skin;
    public int GarageCarIndex=>choice;
    public void ChooseGarageCar(int index){
        if(State!=Phase.Lobby || index<0 || index>=entries.Length || index==choice)return;
        if(Online!=null && Online.InRoom){Online.Configure("car");return;}
        choice=index;PlayerPrefs.SetString("Apex.Garage.Car",SelectedCar.name);PlayerPrefs.Save();ShowCar();
    }
    public void InspectGarageCar(bool inspect){if(showroom)showroom.Inspect(inspect);}
    public void OrbitGarageCar(Vector2 delta){if(showroom)showroom.Orbit(delta);}
    public void SelectLivery(int value){
        if(Online!=null && Online.InRoom){Online.Pick(value);return;}
        ApplyLivery(value);
    }
    public void ApplyLivery(int value){
        if(State!=Phase.Lobby || value<0 || value>=gridSettings.liveries.Length || value==skin)return;
        skin=value;
#if APEX_ONLINE_CHECK || UNITY_EDITOR
        if(!OnlinePairCheck.Running)
#endif
        {PlayerPrefs.SetInt("Apex.Garage.Livery",skin);PlayerPrefs.Save();}
        bool reopen=workshop;bool oldAxle=axle;ShowCar();if(reopen){OpenWorkshop();SelectSlot(oldAxle);}
    }
    public GridLivery ChoiceLivery(int index)=>gridSettings.liveries[index].ForCar(SelectedCar,index==0);
    public void AcceptRoomSelection(RaceSeat seat,string scene){
        if(State!=Phase.Lobby)return;
        int car=System.Array.FindIndex(entries,p=>p.spec.name==seat.car);
        int track=System.Array.FindIndex(tracks,p=>p.scene==scene);
        if(car<0 || track<0)return;
        bool changed=choice!=car || trackIndex!=track || (seat.skin>=0 && skin!=seat.skin);
        choice=car;trackIndex=track;if(seat.skin>=0)skin=seat.skin;
        bool parts=Catalog.Installed(SelectedCar,true)!=seat.diff || Catalog.Installed(SelectedCar,false)!=seat.wheel;
        if(!changed && !parts)return;
#if APEX_ONLINE_CHECK || UNITY_EDITOR
        if(!OnlinePairCheck.Running)
#endif
        {
            PlayerPrefs.SetString("Apex.Garage.Car",SelectedCar.name);PlayerPrefs.SetInt("Apex.Garage.Livery",skin);
            if(parts){Catalog.Install(SelectedCar,true,seat.diff);Catalog.Install(SelectedCar,false,seat.wheel);}
            PlayerPrefs.Save();
        }
        bool inShop=workshop,oldAxle=axle;ShowCar();if(inShop){OpenWorkshop();SelectSlot(oldAxle);}
    }
    public GridLivery RoomLivery(int index,string model){
        var prefab=System.Array.Find(entries,p=>p.spec.name==model);
        return prefab?gridSettings.liveries[index].ForCar(prefab.spec,index==0):ChoiceLivery(index);
    }
    public RaceMessage OnlinePick(string kind)=>new RaceMessage{kind=kind,track=LoadedTrack,car=SelectedCar.name,skin=skin,
        diff=Catalog.Installed(SelectedCar,true),wheel=Catalog.Installed(SelectedCar,false),full=panel.FullGR86Gears};
    public void LoadOnlineTrack(string scene){
        if(State!=Phase.Lobby)return;
        trackIndex=System.Array.FindIndex(tracks,t=>t.scene==scene);
        if(trackIndex<0)throw new System.ArgumentException("未知联机赛道");
        StartCoroutine(Switch(true));
    }
    public string SelectedTrackScene=>LoadedTrack;
    string LoadedTrack=>tracks!=null && tracks.Length>0?tracks[trackIndex].scene:trackScene;
    string trialAccount="";
    public static string TrialKey(string track,int revision,string car,string account=""){
        string key=$"Apex.Trial.{track}.{revision}.{car}."+account.ToLowerInvariant();
#if APEX_ONLINE_CHECK || UNITY_EDITOR
        if(OnlinePairCheck.Running)return "QA."+key;
#endif
        return key;
    }
    void KeepTrial(){
        var t=tracks[trackIndex];
        void Keep(string account){
            string key=TrialKey(t.scene,t.routeRevision,SelectedCar.name,account);
            if(elapsed<PlayerPrefs.GetFloat(key,float.PositiveInfinity))PlayerPrefs.SetFloat(key,elapsed);
        }
        Keep("");
        if(trialAccount.Length>0){
            Keep(trialAccount);
            if(Online.Account==trialAccount)Online.Records("trial",t.scene,t.routeRevision,SelectedCar.name,elapsed);
        }
        PlayerPrefs.Save();
    }
    public void SyncTrials(string account){
        foreach(var t in tracks)foreach(var prefab in entries){
            string model=prefab.spec.name;
            float value=PlayerPrefs.GetFloat(TrialKey(t.scene,t.routeRevision,model,account),0);
            if(value>0)Online.Records("trial",t.scene,t.routeRevision,model,value);
        }
    }
    string RecordingTrack=>tracks!=null && tracks.Length>0 && tracks[trackIndex].routeRevision>0
        ? LoadedTrack+"-v"+tracks[trackIndex].routeRevision : LoadedTrack;
    public string defaultTrackTitle="山脊大奖赛道";
    string TrackName=>tracks!=null && tracks.Length>0?tracks[trackIndex].title:defaultTrackTitle;
    public void NextTrack(){
        if(State!=Phase.Lobby || tracks==null || tracks.Length==0)return;
        if(Online!=null && Online.InRoom){if(Online.Owner==Online.Account)Online.Configure("track");return;}
        ChooseGarageTrack((trackIndex+1)%tracks.Length);
    }
    public void ChooseGarageTrack(int index){
        if(State!=Phase.Lobby || Online!=null && Online.InRoom || tracks==null || index<0 || index>=tracks.Length)return;
        trackIndex=index;RefreshGarage();
    }
    RaceGhost ghost;
    GhostShelf shelf;
    GhostRecording personal;
    GhostHeader pending;
    List<GhostRecording.Frame> pendingFrames;
    double greenLight;
    public void OpenReplays(){
        if(State==Phase.Lobby && shelf!=null)panel.replays.Library(shelf);
    }
    public void OfferReplay(GhostHeader header,List<GhostRecording.Frame> frames){
        if(State!=Phase.Results)return;
        pending=header;pendingFrames=frames;
        panel.replays.Offer();
    }
    public void ChooseSave(){
        if(pending!=null)panel.replays.SaveDialog(shelf,pending);
    }
    public void SkipSave(){pending=null;pendingFrames=null;panel.replays.Decided();}
    public void SaveReplay(int slot,string title,bool useForRace){
        if(pending==null || State!=Phase.Results)return;
        shelf.Save(pending,pendingFrames,title,slot,useForRace);SkipSave();
    }
    public void UseReplay(int slot){
        if(State!=Phase.Lobby)return;
        shelf.SetActive(slot);LoadOpponent();
    }
    void LoadOpponent(){
        if(personal)Destroy(personal);
        personal=shelf?.Active?.Open(SelectedCar,panel.ghostMaterial);
    }
    public RaceCar[] entries;
    public SessionPanel panel;
    [UnityEngine.Serialization.FormerlySerializedAs("motionBlurByKph")]
    public AnimationCurve speedEffectsByKph=new AnimationCurve(
        new Keyframe(35,0,0,0),new Keyframe(80,.27f,.007f,.007f),
        new Keyframe(120,.55f,.0058f,.0058f),new Keyframe(180,.78f,.0026f,.0026f),
        new Keyframe(260,.92f,.0011f,.0011f),new Keyframe(360,1,0,0));
    [Range(0,40)] public float speedFovGain=24;
    [Min(.01f)] public float speedViewResponseSeconds=.18f;
    public UnityEngine.Rendering.VolumeProfile motionBlurProfile;
    public Material airflowMaterial;
    public AnimationCurve airflowByKph=AnimationCurve.EaseInOut(90,0,180,1);
    [Tooltip("相对后轴的纵向位置、相对车身原点的高度（米）")]
    public Vector2 airflowOffset=new Vector2(-.25f,.92f);
    [Min(.01f)] public float airflowLifetime=.13f,airflowWidth=.11f;
    BodyAirflow airflow;
    SpeedMotionBlur speedBlur;
    float baseFov,speedEffect;
    Showroom showroom;
    WorkshopMounts previewMounts;
    bool workshop,axle=true;
    int candidate;
    WorkshopCatalog Catalog=>panel.catalog;
    CarSpec SelectedCar=>entries[choice].spec;
    public DrivingSounds sounds;
    public TyreMarkField tyreMarkPrefab;
    AudioSource signals,wind;
    int shownSecond;
    int audibleLap;
    public enum Phase {Loading,Lobby,Countdown,Driving,Results}
    public Phase State {get;private set;}
    public RaceCar Car {get;private set;}
    Circuit circuit; Camera chase; GameObject preview; int choice,nextGate,lap;
    Transform cameraSubject;
    Vector3 lastSubjectPosition;
    RaceHeadlights headlamps;
    RidgeDawn ridgeDawn;
    RouteNotes notes;
    float countdown,elapsed,lapStart,best,last; bool invalid,practice;
    Vector3 previous;
    public bool showDriveMonitor;
    [Min(.05f)] public float hudInterval=.1f;
    float nextHud;
    public int CurrentLap=>lap;
    public int NextCheckpoint=>nextGate+1;
    IEnumerator Start(){
        PureGrid=PlayerPrefs.GetInt(PureGridKey,1)!=0;
        skin=Mathf.Clamp(PlayerPrefs.GetInt("Apex.Garage.Livery",0),0,gridSettings.liveries.Length-1);
        var saved=PlayerPrefs.GetString("Apex.Garage.Car","");
        choice=System.Array.FindIndex(entries,e=>e.spec.name==saved);
        if(choice<0)choice=Mathf.Max(0,System.Array.FindIndex(entries,e=>e.spec.competition));
        if(sounds){signals=gameObject.AddComponent<AudioSource>();signals.playOnAwake=false;}
        Online=gameObject.AddComponent<OnlineRace>();panel.Connect(this);Online.ConnectGarage(this);yield return Switch(false);
    }
    void StartSignal(){
        int second=Mathf.Max(0,Mathf.CeilToInt(countdown));
        if(second==shownSecond)return;
        shownSecond=second;
        panel.Countdown(second);
        if(signals)PlaySignal(second==0?sounds.go:sounds.ready);
    }
    void PlaySignal(AudioClip clip){
        if(clip)signals.PlayOneShot(clip,sounds.signalGain);
    }
    public void Primary(){
        if(Online!=null && Online.InRoom){
            if(State==Phase.Results)Online.ReturnToRoom();
            else if(State==Phase.Lobby){
                if(!panel.hall.IsOpen && Online.CanStart)Online.StartRoom();
                else panel.hall.Open();
            }
            return;
        }
        if(State==Phase.Results && onlineRound){ExitOnlineTrack();return;}
        if(State==Phase.Lobby || State==Phase.Results)StartCoroutine(Switch(true));
    }
    public void Secondary(){
        if(Online!=null && Online.InRoom){if(State==Phase.Lobby)Online.Configure("car");else Online.Leave();return;}
        if(State==Phase.Lobby){if(entries.Length>1)ChooseGarageCar((choice+1)%entries.Length);}
        else if(State!=Phase.Loading)StartCoroutine(Switch(false));
    }
    IEnumerator Switch(bool race){
        pending=null;pendingFrames=null;
        Grid=null;notes=null;
        cameraKick=appliedKick=Vector3.zero;
        State=Phase.Loading;panel.Loading(race);
        if(signals)signals.Stop();
        var boot=gameObject.scene; SceneManager.SetActiveScene(boot);
        foreach(var name in new[]{LoadedTrack,lobbyScene}){
            var scene=SceneManager.GetSceneByName(name);
            if(scene.isLoaded)yield return SceneManager.UnloadSceneAsync(scene);
        }
        var dest=race?LoadedTrack:lobbyScene;
        yield return SceneManager.LoadSceneAsync(dest,LoadSceneMode.Additive);
        SceneManager.SetActiveScene(SceneManager.GetSceneByName(dest));
        if(race && Online.ExitPending){yield return Switch(false);yield break;}
        onlineRound=race && Online.ActiveRace;
        if(!race){
            Car=null;ghost=null;workshop=false;State=Phase.Lobby;ShowCar();Online.GarageReady();yield break;
        }
        circuit=FindAnyObjectByType<Circuit>(); chase=Camera.main;
        audibleLap=1;
        if(dest=="Ridge" && chase && sounds)circuit.gameObject.AddComponent<RidgeAmbience>().Bind(chase.transform,sounds);
        ridgeDawn=dest=="Ridge" && chase?chase.gameObject.AddComponent<RidgeDawn>():null;
        if(ridgeDawn)ridgeDawn.Bind(circuit);
        headlamps=chase && (ridgeDawn || circuit.GetComponent<MarinaFloodlights>())?chase.gameObject.AddComponent<RaceHeadlights>():null;
        speedEffect=0;
        if(chase)baseFov=chase.fieldOfView;
        if(chase && motionBlurProfile){speedBlur=chase.gameObject.AddComponent<SpeedMotionBlur>();speedBlur.Bind(chase,motionBlurProfile);}
        if(sounds && sounds.wind && chase){
            wind=chase.gameObject.AddComponent<AudioSource>();
            wind.playOnAwake=false;wind.loop=true;wind.clip=sounds.wind;wind.volume=0;wind.Play();
        }
        var marks=tyreMarkPrefab?Instantiate(tyreMarkPrefab,Vector3.zero,Quaternion.identity):null;
        if(Online.ActiveRace || RacingGrid){
            Grid=new GridRace(circuit,tracks!=null && tracks.Length>0?tracks[trackIndex].layout:null,gridSettings,entries[choice],
                entries,PureGrid,skin,Catalog,marks,sounds,Online.StartSeats,Online.LocalSeat,Online.IsGuest);
            Car=Grid.Player.car;
            foreach(var e in Grid.entries)e.car.CarContactImpulse+=OnContactImpulse;
        }else{
            Car=Instantiate(entries[choice],circuit.grid.position,circuit.grid.rotation);
            if(SelectedCar.competition)GarageLivery.Apply(Car.gameObject,skin==0);
            if(Catalog)Car.FitParts(Installed(true),Installed(false));
            if(marks)marks.Track(Car);
            VehicleAudio.Attach(Car,sounds);
        }
        if(airflowMaterial){
            airflow=Car.gameObject.AddComponent<BodyAirflow>();
            airflow.Bind(Car,airflowMaterial,airflowOffset,airflowLifetime);
        }
        if(!Online.ActiveRace)Car.UseRestrictedGears=!panel.FullGR86Gears;
        Car.Driver=new LocalDriver(Car,panel.AdvancedControls,panel.KeyboardRecovery);
        // WheelCollider telemetry is only meaningful on the machine running the physics.
        if(!Online.IsGuest)Car.gameObject.AddComponent<DriveTelemetry>().Begin(this,Car,LoadedTrack);
        trialAccount=Online.Account;
        previous=Car.transform.position;nextGate=1;lap=1;elapsed=lapStart=last=nextHud=0;best=float.PositiveInfinity;invalid=practice=false;
        if(Grid==null)Car.gameObject.AddComponent<PlayerGhostCapture>().Begin(this,RecordingTrack);
        ghost=personal && Grid==null?RaceGhost.Spawn(personal,circuit.transform):null;
        var layout=tracks!=null && tracks.Length>0?tracks[trackIndex].layout:null;
        Follow(true);
        // Keep the opaque race pass up while the start pose and its actual materials reach URP.
        yield return null;
        Follow(true);
        StartingGridViews.DrawStartingFrame(chase);
        yield return null;
        if(Online.ExitPending){yield return Switch(false);yield break;}
        countdown=circuit.startDelay;
        var paint=Grid!=null?Grid.Player.livery.paint:SelectedCar.competition?GarageLivery.paint:SelectedCar.FactoryColor;
        panel.Drive(Car,circuit,layout,TrackName,paint,Online.InRoom);
        if(panel.CoachMode!=0){
            notes=new RouteNotes(Grid?.route??new GridRoute(circuit,layout,gridSettings));
        }
        panel.BindOpponent(ghost);
        panel.map.Field=Grid;
        UpdateHud();
        if(Online.ActiveRace)panel.WaitForDrivers();
        else panel.Countdown(Mathf.CeilToInt(countdown));
        yield return StartingGridViews.PresentHud(chase,panel);
        if(Online.ExitPending){yield return Switch(false);yield break;}
        shownSecond=-1;State=Phase.Countdown;greenLight=Time.fixedTimeAsDouble;
        if(Online.ActiveRace)Online.TrackReady();
        else StartSignal();
        circuit.StartCoroutine(StartingGridViews.WarmApproaches(this,circuit,layout,chase));
    }
    public void ExitOnlineTrack(){if(State!=Phase.Lobby && State!=Phase.Loading)StartCoroutine(Switch(false));}
    public void ShowNetworkFrame(float raceTime,bool finished){
        if(!Online.IsGuest || Grid==null)return;
        elapsed=raceTime;
        if(finished){
            if(State!=Phase.Results && signals)PlaySignal(sounds.finish);
            State=Phase.Results;Grid.Stop();panel.GridFinish(Grid,Online.InRoom);return;
        }
        if(State!=Phase.Driving){
            if(State==Phase.Countdown && shownSecond!=0 && signals)PlaySignal(sounds.go);
            State=Phase.Driving;Grid.Green();panel.ClearSignal();
        }
        if(elapsed>=nextHud){nextHud=elapsed+hudInterval;UpdateHud();}
    }
    void ShowCar(){
        if(preview){preview.SetActive(false);Destroy(preview);}
        showroom=FindAnyObjectByType<Showroom>();
        preview=Instantiate(SelectedCar.body,showroom.display);
        if(SelectedCar.competition)GarageLivery.Apply(preview,skin==0);
        previewMounts=preview.GetComponent<WorkshopMounts>();
        workshop=false;
        RefreshGarage();
    }
    GridLivery GarageLivery=>gridSettings.liveries[skin].ForCar(SelectedCar,skin==0);
    WorkshopCatalog.Part Installed(bool diff)=>Catalog.InstalledPart(SelectedCar,diff);
    public void OpenWorkshop(){if(State!=Phase.Lobby || !Catalog)return;workshop=true;SelectSlot(true);}
    public void SelectSlot(bool diff){
        if(!workshop)return;
        axle=diff;candidate=Catalog.Installed(SelectedCar,axle);PreviewPart();
    }
    public void BrowsePart(int step){
        if(!workshop)return;
        int count=Catalog.Options(axle).Length;
        candidate=(candidate+step+count)%count;PreviewPart();
    }
    public void InstallPart(){
        if(!workshop)return;
        if(Online.InRoom){Online.Fit(axle,candidate);return;}
        Catalog.Install(SelectedCar,axle,candidate);PreviewPart();
    }
    public void CloseWorkshop(){workshop=false;RefreshGarage();}
    void PreviewPart(){
        var options=Catalog.Options(axle);
        var part=options[candidate];
        if(previewMounts)previewMounts.Fit(axle?Installed(false):part);
        panel.ShowPart(SelectedCar,axle,part,Installed(axle),candidate,options.Length);
        showroom.Present(true,axle,part,panel.workshopCard);
    }
    void RefreshGarage(){
        panel.Garage(entries[choice].spec,TrackName);
        if(Catalog){
            if(previewMounts)previewMounts.Fit(Installed(false));
            panel.garageKeys.text=Installed(true).title+"  /  "+Installed(false).title;
        }
        showroom.Present(false,false,null,panel.garageCard);
        shelf=RacingGrid?null:new GhostShelf(RecordingTrack,SelectedCar.name);
        LoadOpponent();panel.replays.Garage(shelf!=null && shelf.At(0)!=null);
        panel.GridGarage(SelectedCar.competition,RacingGrid,PureGrid,GarageLivery);

    }
    void FixedUpdate(){
        if(State==Phase.Countdown){
            if(Online.ActiveRace && !Online.Green)return;
            if(Online.IsGuest && countdown<=Time.fixedDeltaTime)return;
            countdown-=Time.fixedDeltaTime;StartSignal();
            if(countdown<=0){Car.EnabledDrive=true;State=Phase.Driving;previous=Car.transform.position;greenLight=Time.fixedTimeAsDouble;}
            if(State==Phase.Driving)Grid?.Green();
            return;
        }
        if(State!=Phase.Driving)return;
        if(Online.IsGuest){
            if(!Grid.Player.Finished && Car.Chassis.position.y<circuit.resetHeight)ResetCar();
            if(Grid.Player.Finished)Grid.LocateLocal();
            return;
        }
        elapsed=(float)(Time.fixedTimeAsDouble-greenLight);var current=Car.transform.position;
        if(Grid!=null){
            if(!Grid.Player.Finished && current.y<circuit.resetHeight)ResetCar();
            bool ended=Grid.Step(elapsed,Time.fixedDeltaTime);
            lap=Grid.Lap(Grid.Player);nextGate=Grid.Player.next;
            if(ended){
                State=Phase.Results;Grid.Stop();panel.GridFinish(Grid,Online.InRoom);
                if(Online.ActiveRace)Online.SendFrame(true);
                if(signals)PlaySignal(sounds.finish);
                return;
            }
            if(elapsed>1)panel.ClearSignal();
            if(elapsed>=nextHud){nextHud=elapsed+hudInterval;UpdateHud();}
            return;
        }
        if(current.y<circuit.resetHeight){ResetCar();return;}
        if(circuit.Crossed(nextGate,previous,current)){
            if(nextGate==0){
                last=elapsed-lapStart;lapStart=elapsed;if(!invalid)best=Mathf.Min(best,last);invalid=false;
                if(lap==circuit.laps){
                    State=Phase.Results;Car.EnabledDrive=false;panel.Finish(elapsed,best,practice);
                    if(!practice && !onlineRound)KeepTrial();
                    if(signals)PlaySignal(sounds.finish);
                    return;
                }
                lap++;
            }
            nextGate=(nextGate+1)%circuit.gates.Length;
        }
        previous=current;
        if(elapsed>1)panel.ClearSignal();
        if(elapsed<nextHud)return;
        nextHud=elapsed+hudInterval;UpdateHud();
    }
    void UpdateHud(){
        int currentLap=Grid!=null?Grid.Lap(Grid.Player):lap;
        if(State==Phase.Driving && currentLap>audibleLap){
            audibleLap=currentLap;
            if(signals)PlaySignal(sounds.lapChime);
        }
        if(notes!=null && State==Phase.Driving){
            if(Grid!=null && Grid.Player.Finished)panel.QuietCoach();
            else{
                bool lastLap=(Grid!=null?Grid.Lap(Grid.Player):lap)==circuit.laps;
                var call=notes.Observe(Car.Chassis.position,Car.Chassis.linearVelocity,lastLap);
                if(call!=null)panel.ReportTurn(call);
            }
        }
        if(Grid!=null){
            var e=Grid.Watching;
            panel.Instruments(e.car,circuit,Grid.Lap(e),e.next,elapsed,0,0,float.PositiveInfinity,showDriveMonitor && !Grid.Player.Finished);
            panel.GridHud(Grid,elapsed);
            return;
        }
        panel.Instruments(Car,circuit,lap,nextGate,elapsed,lapStart,last,best,showDriveMonitor);
    }
    public void ResetCar(){
        var t=circuit.gates[((Grid?.Player.next??nextGate)+circuit.gates.Length-1)%circuit.gates.Length];
        var pose=Grid!=null && circuit.HasStartingBoxes && Grid.Player.passed==0
            ? Grid.Player.startPose : new Pose(t.position+Vector3.up*.6f,t.rotation);
        Car.ResetDrift();Car.Chassis.position=pose.position;Car.Chassis.rotation=pose.rotation;
        Car.Chassis.linearVelocity=Car.Chassis.angularVelocity=Vector3.zero;previous=Car.Chassis.position;invalid=practice=true;
        speedEffect=0;
        Grid?.ResetPlayer();
        if(notes!=null){notes.ResetAtGate(((Grid?.Player.next??nextGate)+circuit.gates.Length-1)%circuit.gates.Length);panel.QuietCoach();}
    }
    public float RaceTime=>elapsed;
    void Update(){
        if(State!=Phase.Driving || DrivingPreferences.EditingText())return;
        if(DrivingPreferences.Pressed(Keyboard.current,DrivingAction.Telemetry))showDriveMonitor=!showDriveMonitor;
        if(DrivingPreferences.Pressed(Keyboard.current,DrivingAction.Reset) && !(Grid?.Player.Finished??false)){
            ResetCar();
        }
    }
    void LateUpdate(){
        if(!Car || !chase || State==Phase.Loading)return;
        if(ghost && (State==Phase.Driving || State==Phase.Countdown))
            ghost.Sample(State==Phase.Countdown?0:(float)(Time.timeAsDouble-greenLight),Car.transform);
        panel.ShowKeys(GhostArchive.Keys(Car.AppliedInput));
        float kph=(Grid?.Watching.car??Car).Speed*3.6f;
        bool moving=State==Phase.Driving;
        bool speedView=moving && panel.SpeedEffectsEnabled;
        if(speedView){
            float target=Mathf.Clamp01(speedEffectsByKph.Evaluate(kph));
            float blend=1-Mathf.Exp(-Time.deltaTime/Mathf.Max(.01f,speedViewResponseSeconds));
            speedEffect=Mathf.Lerp(speedEffect,target,blend);
            if(target==0 && speedEffect<.001f)speedEffect=0;
        }else speedEffect=0;
        chase.fieldOfView=Mathf.Min(160,baseFov+speedFovGain*speedEffect);
        if(speedBlur)speedBlur.SetStrength(speedEffect);
        if(airflow)airflow.SetStrength(speedView && !MarinaWeather.IsRaining?airflowByKph.Evaluate(Car.Speed*3.6f):0,airflowWidth);
        if(wind){
            float strength=moving?Mathf.Clamp01(sounds.windByKph.Evaluate(kph)):0;
            float blend=1-Mathf.Exp(-Time.deltaTime/sounds.windResponseSeconds);
            wind.volume=Mathf.Lerp(wind.volume,sounds.windGain*strength,blend);
            wind.pitch=Mathf.Lerp(sounds.windPitch.x,sounds.windPitch.y,strength);
        }
        Follow(false);
    }
    void OnDestroy(){if(personal)Destroy(personal);}
    void OnContactImpulse(RaceCar car){
        if(Grid==null || Grid.Watching.car!=car || State!=Phase.Driving)return;
        float delta=car.LastCarImpulse.magnitude/car.Chassis.mass;
        float strength=Mathf.InverseLerp(gridSettings.cameraImpactRange.x,gridSettings.cameraImpactRange.y,delta);
        float distance=strength*gridSettings.cameraImpactTravel;
        if(distance<=cameraKick.magnitude)return;
        var inward=Vector3.ProjectOnPlane(car.Chassis.worldCenterOfMass-car.LastCarContactPoint,Vector3.up);
        cameraKick=-inward.normalized*distance;
    }
    void Follow(bool snap){
        var subject=Grid?.Watching.car??Car;
        var t=subject.transform;
        var spec=subject.spec;
        var translation=t.position-lastSubjectPosition;
        snap|=cameraSubject!=t || translation.sqrMagnitude>225;
        cameraSubject=t;lastSubjectPosition=t.position;
        var direction=t.rotation;
        var offset=spec.cameraOffset;
        offset.z=Mathf.Lerp(-7f,offset.z,DrivingPreferences.ChaseDistance);
        offset.y=Mathf.Lerp(3.4f,offset.y,DrivingPreferences.ChaseHeight);
        var p=t.position+direction*offset;
        // Follow longitudinal travel in the same rendered frame. Damp the orbit on corner entry.
        var carried=chase.transform.position-appliedKick+translation;
        chase.transform.position=snap?p:Vector3.Lerp(carried,p,1-Mathf.Exp(-spec.cameraResponse*Time.deltaTime));
        appliedKick=cameraKick;chase.transform.position+=appliedKick;
        cameraKick*=Mathf.Exp(-Time.deltaTime/Mathf.Max(.01f,gridSettings.cameraImpactDecay));
        float aimDistance=Mathf.Lerp(4f,spec.lookAhead,DrivingPreferences.ChaseDistance);
        var aim=t.position+direction*Vector3.forward*aimDistance+Vector3.up-chase.transform.position;
        if(aim.sqrMagnitude>.001f){
            var rot=Quaternion.LookRotation(aim);
            chase.transform.rotation=Grid!=null && Grid.Player.Finished && !snap?
                Quaternion.Slerp(chase.transform.rotation,rot,1-Mathf.Exp(-spec.cameraResponse*Time.deltaTime)):rot;
        }
        if(ridgeDawn)ridgeDawn.Sample(State==Phase.Countdown?0:elapsed);
        if(headlamps)headlamps.Aim(subject,ridgeDawn?ridgeDawn.LampStrength:1);
    }
}
}

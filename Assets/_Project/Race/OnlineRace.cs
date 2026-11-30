using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Apex {
[DefaultExecutionOrder(-100)]
public sealed class OnlineRace : MonoBehaviour {
    // Each stream has exactly one writer and its own simulation clock.
    sealed class Stream {
        struct Sample { public float time; public NetCarFrame car; }
        readonly List<Sample> samples=new List<Sample>(32);
        float playback,arrival,delay=.085f;
        public int sequence,generation;
        public float time;
        public void Push(NetCarFrame frame,float stamp){
            float now=Time.unscaledTime;
            if(samples.Count==0 || generation!=frame.resetGeneration){samples.Clear();playback=stamp;}
            else if(stamp<=time)return;
            if(arrival>0 && now>arrival){
                float gap=now-arrival,target=Mathf.Clamp(gap+.02f,.085f,.30f);
                delay=Mathf.MoveTowards(delay,target,target>delay?.14f:gap*.05f);
            }
            arrival=now;time=stamp;generation=frame.resetGeneration;
            samples.Add(new Sample{car=frame,time=stamp});if(samples.Count>32)samples.RemoveAt(0);
        }
        public void Show(RaceCar car,float dt){
            if(samples.Count==0)return;
            float depth=time-playback;
            playback=depth>delay+.36f?time-delay:Mathf.Min(time+.08f,playback+dt*Mathf.Clamp(1+(depth-delay)*2,.85f,1.15f));
            while(samples.Count>1 && samples[1].time<=playback)samples.RemoveAt(0);
            var a=samples[0];var b=samples.Count>1?samples[1]:a;
            car.ShowReplica(a.car,b.car,a.time==b.time?1:Mathf.InverseLerp(a.time,b.time,playback),Mathf.Max(0,playback-b.time));
        }
    }
    RaceSession race;
    RaceConnection link;
    RaceEndpoint endpoint;
    OnlineLobby view;
    public string Account {get;private set;}="";
    public string Room {get;private set;}="";
    public string Owner {get;private set;}="";
    public string Track {get;private set;}="";
    public string Status {get;private set;}="正在连接服务器";
    public RaceSeat[] Members {get;private set;}=Array.Empty<RaceSeat>();
    public RaceSeat[] StartSeats {get;private set;}
    public int Bots {get;private set;}
    public bool Authenticating {get;private set;}
    public bool AuthError {get;private set;}
    public bool Connected {get;private set;}
    public bool InRoom=>Room.Length>0;
    public bool CanStart=>InRoom && !ActiveRace && Owner==Account && Members.Length+Bots>=2 && Array.TrueForAll(Members,s=>s.skin>=0 && !s.reviewing);
    public bool ActiveRace=>StartSeats!=null;
    public bool IsGuest=>ActiveRace && Owner!=Account;
    public int LocalSeat {get;private set;}
    public bool Green {get;private set;}
    public bool ExitPending {get;private set;}
    Stream[] streams;
    readonly Dictionary<int,float> departures=new Dictionary<int,float>();
    public string RoomNotice {get;private set;}="";
    public bool Joining {get;private set;}
    public void Records(string kind,string track,int revision,string car,float elapsed=0){
        if(Connected && Account.Length>0)link.Send(new RaceMessage{kind=kind,track=track,revision=revision,car=car,elapsed=elapsed});
    }
    int sequence;
    double localOrigin;
    float nextPing,retry,lastSent=-1;
    int savedFps,savedRenderInterval;
    bool budgetApplied,wasBackground;
    Camera guestCamera;
    readonly float[] drawIntervals=new float[256];
    int drawCount;
    double lastDraw;
    public void ConnectGarage(RaceSession session){
        race=session;wasBackground=Application.runInBackground;
        try{endpoint=JsonUtility.FromJson<RaceEndpoint>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"apex-server.json")));
#if APEX_ONLINE_CHECK || UNITY_EDITOR
            if(OnlinePairCheck.Running){endpoint.port=28462;endpoint.host="127.0.0.1";}
#endif
        }catch(Exception){Status="缺少联机配置";}
        view=gameObject.AddComponent<OnlineLobby>();view.Build(race,this);
        if(endpoint!=null)Connect();
    }
    void Connect(){
        link?.Dispose();Account="";Connected=Authenticating=false;ClearSocial();
        link=new RaceConnection(endpoint.host,endpoint.port,endpoint.pin);SetStatus("正在连接服务器");
    }
    public FriendContact[] Contacts {get;private set;}=Array.Empty<FriendContact>();
    public RoomInvite[] Invites {get;private set;}=Array.Empty<RoomInvite>();
    public void Social(string action,string name="",string body="",long before=0,string room=""){
        if(Account.Length==0)return;
        var msg=action=="accept_invite"?race.OnlinePick(action):new RaceMessage{kind=action};
        msg.name=name;msg.body=body;msg.before=before;msg.room=room;link?.Send(msg);
    }
    void ClearSocial(){
        view?.ClearRecords();
        Contacts=Array.Empty<FriendContact>();Invites=Array.Empty<RoomInvite>();
        view?.ResetSocial();
    }
    public void Logout(){if(!InRoom && Connected){Application.runInBackground=wasBackground;Connect();}}
    void SetStatus(string status,bool error=false){Status=status;AuthError=error;view?.Refresh();}
    public void Auth(string name,string password,bool register){
        if(!Connected || Authenticating || Account.Length>0)return;
        Authenticating=true;
        link.Send(new RaceMessage{kind=register?"register":"login",name=name.Trim(),password=password});
        SetStatus(register?"正在注册":"正在登录");
    }
    public void Join(string code,bool create){
        if(Account.Length==0 || InRoom || Joining)return;
        Joining=true;view.BeginRoomRequest();
        var m=race.OnlinePick(create?"create":"join");m.room=code.Trim().ToUpperInvariant();link.Send(m);
    }
    public void Configure(string field,int delta=1){
        if(InRoom && !ActiveRace)link.Send(new RaceMessage{kind="configure",field=field,delta=delta});
    }
    public void Fit(bool axle,int index){
        if(InRoom && !ActiveRace)link.Send(new RaceMessage{kind="fit",field=axle?"diff":"wheel",delta=index});
    }
    public void Pick(int skin){if(InRoom && !ActiveRace)link.Send(new RaceMessage{kind="pick",skin=skin});}
    public void StartRoom(){if(CanStart)link.Send(new RaceMessage{kind="start"});}
    public void Leave(){if(InRoom)link?.Send(new RaceMessage{kind="leave"});}
    public void ReturnToRoom(){
        if(!InRoom || !ActiveRace || race.State!=RaceSession.Phase.Results)return;
        EndRound();race.ExitOnlineTrack();
    }
    public void GarageReady(){
        if(!InRoom){view.Refresh();return;}
        link?.Send(new RaceMessage{kind="returned"});
        var me=Array.Find(Members,x=>x.name==Account);
        if(me!=null)race.AcceptRoomSelection(me,Track);
        view.Open();
    }
    void EndRound(){
        departures.Clear();StartSeats=null;Green=false;LocalSeat=sequence=0;
        lastSent=-1;streams=null;RenderPipelineManager.endCameraRendering-=RecordDraw;
        if(budgetApplied){
            Application.targetFrameRate=savedFps;OnDemandRendering.renderFrameInterval=savedRenderInterval;budgetApplied=false;
        }
    }
    void ClearRoom(){
        if(ActiveRace)ExitPending=race.State!=RaceSession.Phase.Results;
        Joining=false;RoomNotice="";EndRound();Room="";Owner="";Bots=0;Members=Array.Empty<RaceSeat>();
        view.Refresh();
    }
    void Handle(RaceMessage m){
        switch(m.kind){
        case "hello":
            if(m.version!=5){link.Dispose();link=null;retry=Time.unscaledTime+5;SetStatus("客户端与服务器版本不一致");break;}
            Connected=true;nextPing=Time.unscaledTime+5;SetStatus("服务器已连接");break;
        case "auth":Authenticating=false;Account=m.name;Application.runInBackground=true;SetStatus("已登录");view.Authenticated();race.SyncTrials(Account);break;
        case "records":view.ReceiveRecords(m);break;
        case "social":
            Contacts=m.contacts??Array.Empty<FriendContact>();Invites=m.invites??Array.Empty<RoomInvite>();
            view.ContactsUpdated();break;
        case "history":case "message_notice":case "sent":
            view.ChatEvent(m);break;
        case "notice":case "error":
            if(m.kind=="error" && Account.Length==0){Authenticating=false;SetStatus(m.note,true);break;}
            if(m.action=="create" || m.action=="join" || (Joining && string.IsNullOrEmpty(m.action))){
                Joining=false;if(string.IsNullOrEmpty(m.action))m.action="join";
            }
            view.RequestFeedback(m);break;
        case "room":
            bool enteringRoom=!InRoom;
            Joining=false;Room=m.room;Owner=m.owner;Track=m.track;Members=m.seats;Bots=m.bots;
            var self=Array.Find(Members,s=>s.name==Account);
            if(self!=null)race.AcceptRoomSelection(self,Track);
            view.RoomUpdated();
            if(enteringRoom && race.State==RaceSession.Phase.Lobby)view.Open();break;
        case "load":
            RoomNotice="";departures.Clear();StartSeats=m.seats;LocalSeat=Array.FindIndex(m.seats,s=>s.name==Account);Green=false;
            view.Close();race.LoadOnlineTrack(m.track);break;
        case "aborted":
            if(ActiveRace){EndRound();ExitPending=true;}
            RoomNotice=m.note;view.Refresh();break;
        case "withdrawn":
            if(!ActiveRace || m.seat<=0 || m.seat>=StartSeats.Length)break;
            departures[m.seat]=m.elapsed;
            race.Grid?.Withdraw(m.seat,m.elapsed);break;
        case "go":Green=true;break;
        case "state":
            if(streams==null || !ActiveRace || m.seat<=0 || m.seat>=StartSeats.Length || StartSeats[m.seat].role!=0 || departures.ContainsKey(m.seat) || m.seat==LocalSeat || m.vehicle==null)break;
            var remote=streams[m.seat];
            if(m.sequence<=remote.sequence || (remote.sequence>0 && m.elapsed<remote.time))break;
            if(!IsGuest && race.State==RaceSession.Phase.Driving){
                var e=race.Grid.entries[m.seat];
                bool respawn=remote.generation!=m.vehicle.resetGeneration;
                if(respawn)race.Grid.ResetEntryAt(e,m.vehicle.position);
                race.Grid.Advance(e,m.vehicle.position,Mathf.Min(m.elapsed,race.RaceTime),
                    remote.sequence==0 || respawn?0:Mathf.Clamp(m.elapsed-remote.time,0,.5f));
            }
            remote.sequence=m.sequence;remote.Push(m.vehicle,m.elapsed);break;
        case "frame":case "results":
            if(!Green || !IsGuest || streams==null || race.Grid==null ||
                (race.State!=RaceSession.Phase.Countdown && race.State!=RaceSession.Phase.Driving) ||
                m.scores?.Length!=streams.Length || m.cars?.Length!=1+Bots)break;
            int n=0;
            bool alreadyFinished=race.Grid.Player.Finished;
            for(int i=0;i<streams.Length;i++){
                if(i==0 || StartSeats[i].role!=0)streams[i].Push(m.cars[n++],m.elapsed);
                var e=race.Grid.entries[i];var score=m.scores[i];
                e.progress=score.progress;e.next=score.next;e.passed=score.passed;
                if(!e.retired)e.finish=score.finish<0?float.PositiveInfinity:score.finish;
            }
            if(race.State==RaceSession.Phase.Countdown)localOrigin=Time.fixedTimeAsDouble-m.elapsed;
            race.Grid.SortReplicas();
            if(!alreadyFinished && race.Grid.Player.Finished)race.Grid.ParkLocal();
            race.ShowNetworkFrame(m.elapsed,m.kind=="results");break;
        case "left":
            bool exit=race.State==RaceSession.Phase.Results && m.note=="已退出房间";
            ClearRoom();
            if(exit)race.ExitOnlineTrack();else if(race.State==RaceSession.Phase.Lobby)view.Close();break;
        case "closed":
            if(Account.Length>0)view.AccountLost();
            link=null;Connected=Authenticating=false;Account="";ClearSocial();Application.runInBackground=wasBackground;
            retry=Time.unscaledTime+3;ClearRoom();SetStatus("连接已断开，正在自动重试");break;
        }
    }
    public void TrackReady(){
        streams=new Stream[StartSeats.Length];for(int i=0;i<streams.Length;i++)streams[i]=new Stream();
        foreach(var item in departures)race.Grid.Withdraw(item.Key,item.Value);
        if(IsGuest){
            guestCamera=Camera.main;lastDraw=0;drawCount=0;RenderPipelineManager.endCameraRendering+=RecordDraw;
        }
        savedFps=Application.targetFrameRate;savedRenderInterval=OnDemandRendering.renderFrameInterval;
        budgetApplied=true;ApplyFrameBudget();link.Send(new RaceMessage{kind="ready"});
    }
    void RecordDraw(ScriptableRenderContext context,Camera cam){
        if(cam!=guestCamera)return;double now=Time.realtimeSinceStartupAsDouble;
        if(lastDraw>0)drawIntervals[drawCount++]=(float)((now-lastDraw)*1000);
        lastDraw=now;if(drawCount<drawIntervals.Length)return;Array.Sort(drawIntervals);
        Debug.Log($"Online guest {Screen.width}x{Screen.height}: render median {drawIntervals[128]:F1} ms, p95 {drawIntervals[243]:F1} ms, max {drawIntervals[255]:F1} ms");
        drawCount=0;
    }
    void ApplyFrameBudget(){
        if(!budgetApplied)return;Application.targetFrameRate=savedFps>0?savedFps:60;
        OnDemandRendering.renderFrameInterval=IsGuest || Application.isFocused?savedRenderInterval:Mathf.Max(3,savedRenderInterval);
    }
    void OnApplicationFocus(bool focused){ApplyFrameBudget();}
    static NetCarFrame Capture(RaceCar c){
        c.SampleWheelPresentation();
        return new NetCarFrame{position=c.Chassis.position,rotation=c.Chassis.rotation,tyres=c.WheelRotations,
            wheels=c.WheelSamples,velocity=c.Chassis.linearVelocity,angular=c.Chassis.angularVelocity,
            resetGeneration=c.ResetGeneration,steer=c.wheels[0].steerAngle,speed=c.Speed,forward=c.ForwardSpeed,
            rpm=c.EngineRpm,beta=c.SignedDriftAngle,gear=c.Gear,reverse=c.Reversing,manual=c.ManualGears,
            brakeLights=c.BrakeLampsOn};
    }
    public void SendFrame(bool results){
        if(!ActiveRace || race.Grid==null || streams==null)return;
        float stamp=IsGuest?(float)(Time.fixedTimeAsDouble-localOrigin):race.RaceTime;
        if(!results && stamp-lastSent<.039f)return;
        lastSent=stamp;
        if(IsGuest){
            link.Send(new RaceMessage{kind="state",elapsed=stamp,sequence=++sequence,vehicle=Capture(race.Car)});return;
        }
        var cars=new NetCarFrame[1+Bots];var scores=new RaceScore[StartSeats.Length];int n=0;
        for(int i=0;i<StartSeats.Length;i++){
            var e=race.Grid.entries[i];if(!e.car.Replica)cars[n++]=Capture(e.car);
            scores[i]=new RaceScore{passed=e.passed,next=e.next,progress=e.progress,finish=e.Finished?e.finish:-1};
        }
        link.Send(new RaceMessage{kind=results?"results":"frame",cars=cars,scores=scores,elapsed=stamp});
    }
    void Pump(){while(link!=null && link.Poll(out var m))Handle(m);}
    void FixedUpdate(){
        if(!ActiveRace || !Green || race.State!=RaceSession.Phase.Driving)return;
        Pump();if(!ActiveRace || race.Grid==null || race.State!=RaceSession.Phase.Driving)return;
        foreach(var e in race.Grid.entries)if(!e.retired && e.car.Replica)e.car.MoveReplica();
        SendFrame(false);
    }
    void Update(){
        if(!race)return;Pump();float now=Time.unscaledTime;
        if(link==null && endpoint!=null && now>=retry)Connect();
        if(Connected && now>=nextPing){nextPing=now+5;link.Send(new RaceMessage{kind="ping"});}
        if(ExitPending && race.State!=RaceSession.Phase.Loading){ExitPending=false;race.ExitOnlineTrack();}
        if(streams==null || race.Grid==null)return;
        for(int i=0;i<streams.Length;i++)if(!race.Grid.entries[i].retired && race.Grid.entries[i].car.Replica)streams[i].Show(race.Grid.entries[i].car,Time.unscaledDeltaTime);
    }
    void OnDestroy(){
        RenderPipelineManager.endCameraRendering-=RecordDraw;
        if(budgetApplied){Application.targetFrameRate=savedFps;OnDemandRendering.renderFrameInterval=savedRenderInterval;}
        Application.runInBackground=wasBackground;link?.Dispose();
    }
}
}

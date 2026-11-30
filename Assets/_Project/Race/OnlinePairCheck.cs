#if APEX_ONLINE_CHECK || UNITY_EDITOR
// Opt-in integration run with a separate account database.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

namespace Apex {
public sealed class OnlinePairCheck:MonoBehaviour {
    string role,folder;
    RenderTexture offscreen;
    Camera testCamera;
    bool drawOffscreen;
    InputSettings.BackgroundBehavior previousBackground;
    bool changedInputSettings;
    void LateUpdate(){
        if(!drawOffscreen || !testCamera)return;
        RenderPipeline.SubmitRenderRequest(testCamera,new RenderPipeline.StandardRequest{destination=offscreen});
    }
    void OnDestroy(){
        if(changedInputSettings)InputSystem.settings.backgroundBehavior=previousBackground;
        if(offscreen){offscreen.Release();Destroy(offscreen);}
    }
    static string Folder {
        get {
#if UNITY_EDITOR
            return UnityEditor.SessionState.GetString("Apex.TestRoom.Folder","");
#else
            return Arg("-pairFolder");
#endif
        }
    }
    public static bool Running=>!string.IsNullOrEmpty(Folder);
    static void Quit(int code){
#if UNITY_EDITOR
        UnityEditor.SessionState.EraseString("Apex.TestRoom.Folder");UnityEditor.EditorApplication.isPlaying=false;
#else
        Application.Quit(code);
#endif
    }
    static string Arg(string key){var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,key);return i>=0 && i+1<a.Length?a[i+1]:null;}
    [RuntimeInitializeOnLoadMethod] static void Boot(){
        if(!Running)return;
        DontDestroyOnLoad(new GameObject("Network integration probe",typeof(OnlinePairCheck)));
    }
    void Mark(string text)=>File.AppendAllText(Path.Combine(folder,role+".log"),text+"\n");
    IEnumerator Until(Func<bool> condition,string stage,int seconds=90){
        float end=Time.realtimeSinceStartup+seconds;
        while(!condition() && Time.realtimeSinceStartup<end)yield return null;
        if(!condition()){Mark("FAILED "+stage);Quit(2);throw new Exception(stage);}
        Mark(stage);
    }
    Button Control(SessionPanel panel,string name)=>panel.GetComponentsInChildren<Button>()
        .First(b=>b.name==name && b.IsInteractable());
    void Enter(SessionPanel panel,string field,string value)=>panel.GetComponentsInChildren<InputField>().First(f=>f.name==field).text=value;
    IEnumerator CheckFriends(RaceSession s,bool host){
        var net=s.Online;var panel=s.panel;
        string path=Path.Combine(folder,host?"guest.name":"host.name");
        File.WriteAllText(Path.Combine(folder,role+".name"),net.Account);
        yield return Until(()=>File.Exists(path),"friend account available");
        string friend=File.ReadAllText(path);
        Control(panel,"社交").onClick.Invoke();
        if(host){
            Control(panel,"添加好友入口").onClick.Invoke();Enter(panel,"输入好友账号",friend);Control(panel,"添加好友").onClick.Invoke();
        }else{
            yield return Until(()=>net.Contacts.Any(c=>c.name==friend && c.relation=="incoming"),"received friend request");
            Control(panel,"好友申请").onClick.Invoke();Control(panel,"同意").onClick.Invoke();
        }
        yield return Until(()=>net.Contacts.Any(c=>c.name==friend && c.relation=="friend"),"friend confirmed");
        Control(panel,"返回").onClick.Invoke();Control(panel,friend).onClick.Invoke();Control(panel,"私聊").onClick.Invoke();
        string message=host?"发车吗？":"马上来";
        string expected=host?"马上来":"发车吗？";
        Enter(panel,"给好友发消息",message);Control(panel,"发送").onClick.Invoke();
        yield return Until(()=>panel.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(expected)),"friend reply displayed in conversation");
        if(Application.isEditor && File.Exists(Path.Combine(folder,"capture"))){
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder,"chat.png"));
            yield return new WaitForSecondsRealtime(.5f);
        }
        Control(panel,"返回").onClick.Invoke();Control(panel,"返回").onClick.Invoke();
    }
    IEnumerator CheckFirstSelection(TMP_InputField field,string value,string capture){
        field.text=value;yield return null;
        var pos=RectTransformUtility.WorldToScreenPoint(null,field.textViewport.TransformPoint(field.textViewport.rect.center));
        var pointer=new PointerEventData(EventSystem.current){position=pos,button=PointerEventData.InputButton.Left};
        ExecuteEvents.Execute(field.gameObject,pointer,ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(field.gameObject,pointer,ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(field.gameObject,pointer,ExecuteEvents.pointerClickHandler);
        yield return null;yield return new WaitForEndOfFrame();
        var caret=field.textViewport.Find("Caret");var mesh=caret.GetComponent<CanvasRenderer>().GetMesh();
        var chars=field.textComponent.textInfo.characterInfo;
        float advance=chars[value.Length-1].xAdvance-chars[0].origin;
        if(!field.isFocused || Mathf.Abs(field.selectionStringAnchorPosition-field.selectionStringFocusPosition)!=value.Length ||
            !mesh || Mathf.Abs(mesh.bounds.size.x-advance)>1 || mesh.bounds.size.y<field.textComponent.fontSize)
            throw new Exception("first click selection does not cover the text: "+capture);
        Mark(capture+" selected="+value.Length+" width="+mesh.bounds.size.x.ToString("F1")+" text="+advance.ToString("F1"));
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,capture+".png"));yield return null;
    }
    IEnumerator CheckLobby(RaceSession s,string name,string secret){
        var panel=s.panel;var net=s.Online;
        bool Visible(string label)=>panel.GetComponentsInChildren<Button>().Any(b=>b.name==label && b.IsInteractable());
        if(!Visible("登录") || Visible("社交"))throw new Exception("signed-out entry");
        var password=panel.signIn.password;var account=panel.signIn.account;
        account.text="";
        var bounds=(RectTransform)password.transform;
        if(password.textComponent.rectTransform.rect.width>=bounds.rect.width || password.asteriskChar!='•')throw new Exception("password layout");
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"login.png"));
        yield return null;
        yield return CheckFirstSelection(account,"XueYue","account-first-select");
        yield return CheckFirstSelection(password,"123456","password-first-select");
        password.caretBlinkRate=0;password.text="x";password.MoveTextEnd(false);yield return null;
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"password-focus.png"));yield return null;
        Control(panel,"密码可见性").onClick.Invoke();
        if(password.inputType!=TMP_InputField.InputType.Standard || password.text!="x")throw new Exception("password reveal");
        Control(panel,"单机游玩").onClick.Invoke();
        if(!panel.launch.IsInteractable() || Visible("社交") || Visible("房间"))throw new Exception("offline lobby");
        Control(panel,"成绩册").onClick.Invoke();Control(panel,"返回").onClick.Invoke();
        Control(panel,"账号").onClick.Invoke();
        if(password.inputType!=TMP_InputField.InputType.Password || password.text.Length!=0)throw new Exception("password not reset");
        account.text=name;password.text=secret;
        Control(panel,"登录").onClick.Invoke();
        yield return Until(()=>Visible("注册账号") && panel.signIn.status.text.Contains("不正确"),"rejected login stays in sign-in");
        Control(panel,"注册账号").onClick.Invoke();
        panel.signIn.login.onClick.Invoke();
        yield return Until(()=>net.Account==name && Visible("社交") && Visible("房间"),"registration opens lobby");
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"home.png"));
        yield return null;
        Control(panel,"社交").onClick.Invoke();
        if(Visible("添加好友"))throw new Exception("blank friend request");
        File.WriteAllText(Path.Combine(folder,"open-social"),name);
        yield return Until(()=>File.Exists(Path.Combine(folder,"friend-online")),"peer ready");
        Control(panel,"添加好友入口").onClick.Invoke();Enter(panel,"输入好友账号","车队领航");Control(panel,"添加好友").onClick.Invoke();
        yield return Until(()=>net.Contacts.Any(c=>c.name=="车队领航" && c.relation=="friend"),"friend added from lobby");
        Control(panel,"返回").onClick.Invoke();Control(panel,"好友申请").onClick.Invoke();
        yield return Until(()=>Visible("同意"),"received second friend request");
        Control(panel,"同意").onClick.Invoke();
        Control(panel,"返回").onClick.Invoke();Control(panel,"返回").onClick.Invoke();Control(panel,"房间").onClick.Invoke();
        yield return Until(()=>net.Contacts.Any(c=>c.name=="试跑搭档" && c.relation=="friend"),"accepted friend while navigating");
        if(panel.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("成为好友")) || Visible("加入房间"))throw new Exception("stale room feedback or empty join enabled");
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"rooms.png"));yield return null;
        Enter(panel,"好友的 6 位房间号","FFFF");
        if(Visible("加入房间"))throw new Exception("incomplete room code");
        Enter(panel,"好友的 6 位房间号","FFFFFF");Control(panel,"加入房间").onClick.Invoke();
        yield return Until(()=>panel.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("房间不存在")) && Visible("加入房间"),"room rejection shown on room page; retry enabled");
        Control(panel,"返回大厅").onClick.Invoke();Control(panel,"社交").onClick.Invoke();Control(panel,"消息").onClick.Invoke();
        Control(panel,"车队领航").onClick.Invoke();Control(panel,"私聊").onClick.Invoke();
        if(Visible("发送"))throw new Exception("empty chat send enabled");
        Enter(panel,"给好友发消息","房间见");Control(panel,"发送").onClick.Invoke();
        yield return Until(()=>panel.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("收到，发车见")),"separate chat received peer reply");
        Control(panel,"返回").onClick.Invoke();Control(panel,"返回").onClick.Invoke();
        Control(panel,"房间").onClick.Invoke();Control(panel,"房间邀请").onClick.Invoke();
        yield return Until(()=>Visible("加入"),"room invitation listed separately");
        Control(panel,"加入").onClick.Invoke();
        yield return Until(()=>net.InRoom && Visible("离开房间"),"accepted invitation opens room");
        Control(panel,"离开房间").onClick.Invoke();Control(panel,"确认离开").onClick.Invoke();
        yield return Until(()=>!net.InRoom && Visible("社交"),"leaving room returns to lobby");
        Control(panel,"社交").onClick.Invoke();
        Control(panel,"车队领航").onClick.Invoke();
        Button RemoveFriend()=>Control(panel,"删除好友");
        RemoveFriend().onClick.Invoke();
        if(!panel.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("「车队领航」")))throw new Exception("missing confirmation target");
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"confirm-remove.png"));yield return null;
        Control(panel,"取消").onClick.Invoke();
        if(!net.Contacts.Any(c=>c.name=="车队领航"))throw new Exception("cancel removed friend");
        RemoveFriend().onClick.Invoke();Control(panel,"确认删除").onClick.Invoke();
        yield return Until(()=>!net.Contacts.Any(c=>c.name=="车队领航") && !Visible("车队领航"),"friend disappeared locally");
        yield return Until(()=>File.Exists(Path.Combine(folder,"peer-removed")),"remote peer received updated friend list");
        Control(panel,"返回").onClick.Invoke();Control(panel,"账号").onClick.Invoke();
        if(net.Account!=name)throw new Exception("opening account page signed out");
        Control(panel,"确认退出账号").onClick.Invoke();
        yield return Until(()=>net.Account.Length==0 && Visible("登录") && !Visible("社交"),"logout protects social pages");
        account.text=name;password.text=secret;Control(panel,"登录").onClick.Invoke();
        yield return Until(()=>net.Account==name && Visible("社交"),"login returns to garage");
    }
    IEnumerator CheckTrials(RaceSession s){
        if(s.RacingGrid)s.ToggleGrid();
        var selection=s.OnlinePick("selection");
        var track=System.Array.Find(s.tracks,t=>t.scene==selection.track);
        string local=RaceSession.TrialKey(selection.track,track.routeRevision,selection.car);
        PlayerPrefs.DeleteKey(local);
        for(int run=0;run<2;run++){
            s.Primary();
            yield return Until(()=>s.State==RaceSession.Phase.Driving,"time trial started");
            if(run==0)s.ResetCar();
            var course=FindAnyObjectByType<Circuit>();
            yield return new WaitForSeconds(1.2f);
            s.Car.Chassis.isKinematic=true;
            int remaining=2*course.gates.Length*course.laps;
            while(s.State==RaceSession.Phase.Driving && remaining-->0){
                var gate=course.gates[s.NextCheckpoint-1];
                foreach(float side in new[]{-1f,1f}){
                    var position=gate.position+gate.forward*side+Vector3.up*.5f;
                    s.Car.transform.position=position;s.Car.Chassis.position=position;
                    Physics.SyncTransforms();
                    yield return new WaitForFixedUpdate();yield return new WaitForFixedUpdate();
                }
            }
            yield return Until(()=>s.State==RaceSession.Phase.Results,"timed gates completed");
            if(PlayerPrefs.HasKey(local)!=(run==1))throw new Exception("invalid local PB qualification");
        }
        string time=SessionPanel.Clock(PlayerPrefs.GetFloat(local));
        s.Secondary();yield return Until(()=>s.State==RaceSession.Phase.Lobby,"garage after time trial");
        Control(s.panel,"成绩册").onClick.Invoke();
        yield return Until(()=>s.panel.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(s.Online.Account) && t.text.Contains(time)),"valid time in account leaderboard");
        Control(s.panel,"返回").onClick.Invoke();s.panel.hall.Close();
        PlayerPrefs.DeleteKey(local);PlayerPrefs.DeleteKey(RaceSession.TrialKey(selection.track,track.routeRevision,selection.car,s.Online.Account));
        PlayerPrefs.Save();
    }
    IEnumerator CheckWithdrawal(RaceSession s){
        var net=s.Online;
        net.Join("",true);yield return Until(()=>net.InRoom,"created withdrawal room");
        File.WriteAllText(Path.Combine(folder,"code.txt"),net.Room);
        yield return Until(()=>net.CanStart,"guest joined duel");net.StartRoom();
        yield return Until(()=>s.State==RaceSession.Phase.Driving,"started duel");
        File.WriteAllText(Path.Combine(folder,"green"),"ok");
        yield return Until(()=>s.Grid!=null && s.Grid.entries[1].retired,"guest dropped; retained original seat");
        float stamp=s.RaceTime;
        yield return Until(()=>s.State==RaceSession.Phase.Driving && s.RaceTime>stamp+.4f,"survivor clock advances");
        // Exercise the normal gate adjudication and finish screen without running a whole lap.
        var grid=s.Grid;var player=grid.Player;
        int gates=grid.course.gates.Length*grid.course.laps;
        for(int i=0;i<gates;i++){
            var gate=grid.course.gates[player.next];
            player.previous=gate.position-gate.forward;
            grid.Advance(player,gate.position+gate.forward,s.RaceTime,.02f);
        }
        yield return Until(()=>s.State==RaceSession.Phase.Results,"surviving driver finished");
        if(!s.panel.results.GetComponentsInChildren<TMPro.TMP_Text>().Any(t=>t.text=="退赛"))
            throw new Exception("missing retirement label");
        net.ReturnToRoom();
        yield return Until(()=>s.State==RaceSession.Phase.Lobby && s.panel.hall.IsOpen,"back in original room");
        Control(s.panel,"成绩册").onClick.Invoke();
        Control(s.panel,"切换记录").onClick.Invoke();
        yield return Until(()=>s.panel.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(net.Account) && t.text.Contains("退赛")),"history shows winner and retired guest");
        Control(s.panel,"返回").onClick.Invoke();net.Leave();
        yield return Until(()=>!net.InRoom,"left first room");
        string other=Path.Combine(folder,"guest-room");
        yield return Until(()=>File.Exists(other),"next room ready");net.Join(File.ReadAllText(other),false);
        yield return Until(()=>net.InRoom && net.Owner!=net.Account,"joined as guest");
        string original=net.Room;
        yield return Until(()=>s.State==RaceSession.Phase.Driving,"guest driving");
        File.WriteAllText(Path.Combine(folder,"drop-host"),"ok");
        yield return Until(()=>s.State==RaceSession.Phase.Lobby && net.Owner==net.Account && net.Room==original && s.panel.hall.IsOpen,"host dropped; client returned to same room as host");
        File.WriteAllText(Path.Combine(folder,"pass"),"ok");Quit(0);
    }
    IEnumerator Start(){
        folder=Folder;
        role=Application.isEditor?(File.Exists(Path.Combine(folder,"editor-guest"))?"guest":"host"):Arg("-pairRole");
        bool host=role=="host";
        Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
        var s=FindAnyObjectByType<RaceSession>();
        yield return Until(()=>s && s.State==RaceSession.Phase.Lobby && s.Online.Connected,"TLS connected");
        var net=s.Online;var secret=Guid.NewGuid().ToString("N");
        string name="probe_"+role+"_"+Guid.NewGuid().ToString("N").Substring(0,6);
        if(File.Exists(Path.Combine(folder,"test-lobby")))yield return CheckLobby(s,name,secret);
        else net.Auth(name,secret,true);
        yield return Until(()=>net.Account.Length>0,"registered");
        if(File.Exists(Path.Combine(folder,"test-withdrawal"))){
            if(File.Exists(Path.Combine(folder,"test-trials")))yield return CheckTrials(s);
            yield return CheckWithdrawal(s);yield break;
        }
        string codePath=Path.Combine(folder,"code.txt");
        s.SelectLivery(0);
        bool socialRun=File.Exists(Path.Combine(folder,"social"));
        if(socialRun)yield return CheckFriends(s,host);
        var startButton=s.panel.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b=>b.name=="开始比赛");
        if(host){
            net.Join("",true);yield return Until(()=>net.InRoom,"created");
            yield return Until(()=>startButton.isActiveAndEnabled && !startButton.interactable,"host start visible while alone");
            if(!File.Exists(Path.Combine(folder,"ridge"))){
                var oldTrack=net.Track;net.Configure("track");
                yield return Until(()=>net.Track!=oldTrack,"changed course inside room");
            }
            File.WriteAllText(codePath,net.Room);
            if(socialRun){
                Control(s.panel,"车位操作").onClick.Invoke();Control(s.panel,"邀请好友").onClick.Invoke();
                Control(s.panel,"邀请").onClick.Invoke();
                Control(s.panel,"返回").onClick.Invoke();Control(s.panel,"返回").onClick.Invoke();
            }
        }else{
            yield return Until(()=>File.Exists(codePath),"found room");
            if(socialRun){
                yield return Until(()=>net.Invites.Length==1,"received room invite");
                Control(s.panel,"房间").onClick.Invoke();Control(s.panel,"房间邀请").onClick.Invoke();Control(s.panel,"加入").onClick.Invoke();
            }else net.Join(File.ReadAllText(codePath),false);
            yield return Until(()=>net.InRoom,"joined");
        }
        yield return Until(()=>net.Members.Length==2 && net.Members[0].skin==0 && net.Members[1].skin>0,
            "joining with the host's color assigned a spare automatically");
        bool fullGrid=File.Exists(Path.Combine(folder,"full-grid"));
        int bots=fullGrid?2:File.Exists(Path.Combine(folder,"duel"))?0:1;
        var buttons=s.panel.GetComponentsInChildren<UnityEngine.UI.Button>(true);
        if(!host){
            var mine=Array.Find(net.Members,m=>m.name==net.Account);
            buttons.First(b=>b.name=="切换车型").onClick.Invoke();
            buttons.First(b=>b.name=="差速器").onClick.Invoke();
            buttons.First(b=>b.name=="轮面").onClick.Invoke();
            yield return Until(()=>net.Members.Any(m=>m.name==net.Account && m.car!=mine.car && m.diff!=mine.diff && m.wheel!=mine.wheel),"changed own car and both parts in room");
            File.WriteAllText(Path.Combine(folder,"garage-ready"),"OK");
        }
        if(host){
            yield return Until(()=>File.Exists(Path.Combine(folder,"garage-ready")),"guest loadout confirmed");
            var slot=buttons.First(b=>b.name=="车位操作" && b.isActiveAndEnabled && b.interactable);
            slot.onClick.Invoke();Control(s.panel,"添加 AI").onClick.Invoke();
            yield return Until(()=>net.Bots==1,"added AI with plus");
            slot.onClick.Invoke();yield return Until(()=>net.Bots==0,"removed AI");
            for(int count=1;count<=bots;count++){
                buttons.Where(b=>b.name=="车位操作" && b.isActiveAndEnabled && b.interactable)
                    .First(b=>b.GetComponentInChildren<UnityEngine.UI.Text>().text.Contains("添加")).onClick.Invoke();
                Control(s.panel,"添加 AI").onClick.Invoke();
                yield return Until(()=>net.Bots==count,"selected AI count "+count);
            }
            if(File.Exists(Path.Combine(folder,"capture"))){
                yield return new WaitForSecondsRealtime(1);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,"room.png"));
                yield return new WaitForSecondsRealtime(.5f);
            }
            yield return Until(()=>startButton.isActiveAndEnabled && startButton.interactable,"host start visible and enabled");
            startButton.onClick.Invoke();
        }
        yield return Until(()=>s.State==RaceSession.Phase.Driving && net.ActiveRace,"green");
        var car=s.Car;var start=car.transform.position;
        testCamera=Camera.main;
        if(!host && Arg("-offscreen")!=null){
            offscreen=new RenderTexture(Screen.width,Screen.height,24);
            offscreen.Create();drawOffscreen=true;
        }
        Mark("graphics "+SystemInfo.graphicsDeviceName+" camera="+testCamera+" pipeline="+GraphicsSettings.currentRenderPipeline);
        if(net.StartSeats.Select(x=>x.skin).Distinct().Count()!=2+bots || net.StartSeats.Count(x=>x.role!=0)!=bots)
            throw new Exception("roster");
        Mark("roster "+string.Join(",",net.StartSeats.Select(x=>x.car+"/"+x.skin+"/"+x.role)));
        Keyboard keyboard=null;
        GameObject wall=null;Vector3 wallStart=default,travel=default;
        RaceCar observed=null;
        if(host){
            s.Car.Driver=new GridDriver(s.Grid,s.Grid.Player);
            observed=s.Grid.entries[1].car;
            if(!observed.Replica || !observed.Chassis.isKinematic)throw new Exception("host simulating guest");
            wallStart=observed.transform.position;travel=observed.transform.forward;
            wall=new GameObject("QA wall only present on the host");wall.transform.SetPositionAndRotation(wallStart+travel*5+Vector3.up,observed.transform.rotation);
            wall.AddComponent<BoxCollider>().size=new Vector3(2.1f,3,.45f);
        }
        else{
            previousBackground=InputSystem.settings.backgroundBehavior;changedInputSettings=true;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard=InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keyboard);
            yield return Until(()=>{
                keyboard.MakeCurrent();InputSystem.QueueStateEvent(keyboard,new KeyboardState(DrivingPreferences.KeyFor(DrivingAction.Throttle)));
                return Vector3.Distance(car.transform.position,start)>10;
            },"guest accelerator moved car",35);
            if(car.Replica || car.Chassis.isKinematic)throw new Exception("local driver has no authority");
            yield return CheckSteering(car,net,keyboard);
        }
        if(host){
            yield return Until(()=>Vector3.Dot(observed.Chassis.position-wallStart,travel)>8,"owner crossed host-only wall and host followed",12);
            Destroy(wall);
        }
        var field=FindAnyObjectByType<TyreMarkField>();
        var mesh=field.GetComponent<MeshFilter>().sharedMesh;
        int moving=0,stalled=0,smoke=0,hits=0;float maxGap=0;
        var last=car.transform.position;
        var emitters=s.Grid.entries.Select(e=>e.car.GetComponentInChildren<TyreSlipPlume>().GetComponentInChildren<ParticleSystem>()).ToArray();
        var durations=new List<float>();
        var camera=Camera.main;double lastRender=0;
        void Rendered(ScriptableRenderContext context,Camera cam){
            if(cam!=camera)return;
            double now=Time.realtimeSinceStartupAsDouble;
            if(lastRender>0)durations.Add((float)((now-lastRender)*1000));
            lastRender=now;
        }
        RenderPipelineManager.endCameraRendering+=Rendered;
        float end=Time.realtimeSinceStartup+7;
        while(Time.realtimeSinceStartup<end){
            yield return null;
            if(!car){
                RenderPipelineManager.endCameraRendering-=Rendered;
                Mark("FAILED peer left during drive sample");Quit(2);yield break;
            }
            var pos=car.transform.position;
            if(car.Speed>6){moving++;if((pos-last).sqrMagnitude<.000001f)stalled++;}
            last=pos;
            foreach(var emitter in emitters)if(emitter)smoke=Mathf.Max(smoke,emitter.particleCount);
            for(int w=0;w<4;w++)if(car.TyreContact(w,out _,out var point,out var normal,out _)){
                hits++;
                maxGap=Mathf.Max(maxGap,Vector3.ProjectOnPlane(car.tires[w].position-point,normal).magnitude);
            }
        }
        RenderPipelineManager.endCameraRendering-=Rendered;
        durations.Sort();
        if(durations.Count>0)Mark($"rendered {Screen.width}x{Screen.height}: frames={durations.Count} median={durations[durations.Count/2]:F1}ms p95={durations[(int)(durations.Count*.95f)]:F1}ms max={durations[durations.Count-1]:F1}ms");
        Mark($"visuals: movingFrames={moving} heldFrames={stalled} markTriangles={mesh.GetIndexCount(0)/3} peakParticles={smoke} contacts={hits} wheelLateralError={maxGap:F4}m");
        if(moving<10 || stalled>moving*.25f || mesh.GetIndexCount(0)==0 || hits==0 || smoke==0 || maxGap>.04f){
            Mark("FAILED presentation");Quit(2);yield break;
        }
        if(!host){
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            int generation=car.ResetGeneration;
            s.ResetCar();
            yield return Until(()=>car.ResetGeneration!=generation,"local reset applied on guest",6);
        }
        if(File.Exists(Path.Combine(folder,"quick"))){
            if(host)yield return Until(()=>File.Exists(Path.Combine(folder,"guest.done")),"guest completed driving check",90);
            File.WriteAllText(Path.Combine(folder,role+".done"),"PASS");Quit(0);yield break;
        }
        if(fullGrid){
            var title=s.panel.sessionTitle;
            yield return Until(()=>title.isActiveAndEnabled && title.text.StartsWith("收车"),"finish countdown visible",300);
            float first=-1,lastShown=-1,maxError=0;
            while(s.State==RaceSession.Phase.Driving){
                var parts=title.text.Split(new[]{'　',' '},StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length!=3 || parts[0]!="收车" || !float.TryParse(parts[1],out float shown)){
                    Mark("FAILED finish HUD "+title.text);Quit(2);yield break;
                }
                if(first<0)first=shown;
                if(lastShown>=0 && shown>lastShown+.1f){Mark("FAILED countdown restarted");Quit(2);yield break;}
                lastShown=shown;
                maxError=Mathf.Max(maxError,Mathf.Abs(shown-(s.Grid.order[0].finish+s.Grid.tune.finishWindow-s.RaceTime)));
                yield return null;
            }
            Mark($"finish HUD first={first:F1}s last={lastShown:F1}s maxClockError={maxError:F2}s");
            if(first<29 || lastShown>=1 || maxError>.5f){Mark("FAILED finish HUD timing");Quit(2);yield break;}
        }
        yield return Until(()=>s.State==RaceSession.Phase.Results,"results",360);
        Mark("order "+string.Join(",",s.Grid.order.Select(x=>x.slot+"/"+x.passed+"/"+(x.Finished?x.finish.ToString("F2"):"DNF"))));
        if(socialRun){
            string code=net.Room,track=net.Track;int skin=s.Skin;
            if(!host)yield return Until(()=>File.Exists(Path.Combine(folder,"host-return")),"host back first");
            if(s.panel.retry.GetComponentInChildren<Text>().text!="返回房间")throw new Exception("return button");
            s.panel.retry.onClick.Invoke();
            yield return Until(()=>s.State==RaceSession.Phase.Lobby && net.Room==code && s.panel.hall.IsOpen &&
                !net.Members.First(m=>m.name==net.Account).reviewing,"returned to same room");
            if(!host)File.WriteAllText(Path.Combine(folder,"guest-return"),"ok");
            if(host){
                if(net.CanStart || net.Bots!=bots || net.Track!=track || s.Skin!=skin)throw new Exception("room return");
                File.WriteAllText(Path.Combine(folder,"host-return"),"ok");
                yield return Until(()=>net.CanStart && File.Exists(Path.Combine(folder,"guest-return")),"both back in room");
                startButton.onClick.Invoke();
            }
            yield return Until(()=>s.State==RaceSession.Phase.Driving && net.Room==code && float.IsInfinity(s.Grid.Deadline)
                && s.RaceTime>1 && s.RaceTime<10,"next race started with a fresh clock",60);
        }
        if(host)yield return Until(()=>File.Exists(Path.Combine(folder,"guest.done")),"guest received results");
        File.WriteAllText(Path.Combine(folder,role+".done"),"PASS");
        if(host)net.Leave();
        Quit(0);
    }
    IEnumerator CheckSteering(RaceCar car,OnlineRace net,Keyboard board){
        var camera=Camera.main;
        foreach(var sign in new[]{1,-1}){

            float initialSteer=car.WheelSamples[0].steer;
            var initialForward=car.transform.forward;
            double keyTime=Time.realtimeSinceStartupAsDouble,applied=-1,rack=-1,yaw=-1,simulatedRack=-1;
            int inputTick=0,draws=0;
            void ObserveDrive(DriveCommand cmd){
                if(inputTick!=0 || cmd.steer*sign<.5f)return;
                applied=(Time.realtimeSinceStartupAsDouble-keyTime)*1000;
                inputTick=Time.frameCount;
            }
            void ObserveRender(ScriptableRenderContext context,Camera cam){
                if(cam!=camera || inputTick==0)return;
                draws++;
                double ms=(Time.realtimeSinceStartupAsDouble-keyTime)*1000;
                if(rack<0 && (car.WheelSamples[0].steer-initialSteer)*sign>.05f)rack=ms;
                if(yaw<0 && sign*Vector3.SignedAngle(initialForward,car.transform.forward,Vector3.up)>.1f)yaw=ms;
            }
            car.DrivingStep+=ObserveDrive;RenderPipelineManager.endCameraRendering+=ObserveRender;
            board.MakeCurrent();InputSystem.QueueStateEvent(board,new KeyboardState(DrivingPreferences.KeyFor(DrivingAction.Throttle),sign==1?DrivingPreferences.KeyFor(DrivingAction.Right):DrivingPreferences.KeyFor(DrivingAction.Left)));
            while(Time.realtimeSinceStartupAsDouble-keyTime<1.0){
                board.MakeCurrent();InputSystem.QueueStateEvent(board,new KeyboardState(DrivingPreferences.KeyFor(DrivingAction.Throttle),sign==1?DrivingPreferences.KeyFor(DrivingAction.Right):DrivingPreferences.KeyFor(DrivingAction.Left)));
                if(simulatedRack<0 && (car.wheels[0].steerAngle-initialSteer)*sign>.05f)
                    simulatedRack=(Time.realtimeSinceStartupAsDouble-keyTime)*1000;

                if(rack>=0 && yaw>=0)break;
                yield return null;
            }
            car.DrivingStep-=ObserveDrive;RenderPipelineManager.endCameraRendering-=ObserveRender;
            Mark($"steer {sign}: inputTick={inputTick} keyToPhysics={applied:F1}ms simulatedRack={simulatedRack:F1}ms keyToRenderedRack={rack:F1}ms keyToHeadingChange={yaw:F1}ms draws={draws}");

            if(applied<0 || rack<0){
                Mark("FAILED steering latency");Quit(2);yield break;
            }
            InputSystem.QueueStateEvent(board,new KeyboardState(DrivingPreferences.KeyFor(DrivingAction.Throttle)));
            yield return new WaitForSecondsRealtime(.4f);
        }
    }
}
}
#endif

#if APEX_VISUAL_CHECK
using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Apex {
// Included only in the verification player. The shipping executable has no capture driver.
public sealed class RaceVisualTour : MonoBehaviour {
    static string output;
    Keyboard keyboard;
    void OnEnable(){Application.logMessageReceived+=OnMessage;}
    void OnDisable(){Application.logMessageReceived-=OnMessage;}
    static void OnMessage(string message,string stack,LogType type){
        if(type!=LogType.Exception)return;
        File.AppendAllText(Path.Combine(output,"capture.txt"),message+Environment.NewLine+stack+Environment.NewLine);
        Application.Quit(2);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){
        var args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-artOutput");
        if(i<0 || i+1>=args.Length)return;
        output=Path.GetFullPath(args[i+1]);Directory.CreateDirectory(output);
        var host=new GameObject("Visual test drive");
        DontDestroyOnLoad(host);host.AddComponent<RaceVisualTour>();
    }
    IEnumerator Start(){
        Application.runInBackground=true;
        var session=FindAnyObjectByType<RaceSession>();
        if(!session){Debug.LogError("Visual review has no active RaceSession");Application.Quit(2);yield break;}
        yield return Await(session,RaceSession.Phase.Lobby);
        session.panel.signIn.offline.onClick.Invoke();
        // Offline sign-in restores the normal client's focus policy. The test renderer is unattended.
        Application.runInBackground=true;
        keyboard=InputSystem.AddDevice<Keyboard>();
        session.ChooseGarageCar(Array.FindIndex(session.entries,car=>car.spec.frontWheelDrive));
        session.ChooseGarageTrack(Array.FindIndex(session.tracks,t=>t.scene=="MarinaBay"));
        if(!session.RacingGrid)session.ToggleGrid();
        yield return null;
        yield return DrivingSettingsCheck.Run(session,keyboard,output);
        yield return Capture(session,"Showroom");session.Primary();
        yield return Await(session,RaceSession.Phase.Driving);
        yield return Accelerate(session);
        DrivingSettingsCheck.VerifyRanking(session.panel);
        yield return Station(session,0,4,"MarinaGrid");
        yield return Station(session,2,-55,"MarinaQuay");
        yield return Station(session,0,0,"MarinaArcade",484);
        yield return Station(session,0,0,"MarinaShops",1496);
        yield return Station(session,7,-55,"MarinaMarket");
        yield return Station(session,10,0,"MarinaCivic");
        session.Secondary();
        yield return Await(session,RaceSession.Phase.Lobby);
        session.ChooseGarageCar(Array.FindIndex(session.entries,car=>!car.spec.frontWheelDrive));
        session.ChooseGarageTrack(Array.FindIndex(session.tracks,t=>t.scene=="Ridge"));
        if(session.RacingGrid)session.ToggleGrid();
        session.Primary();yield return Await(session,RaceSession.Phase.Driving);
        yield return Station(session,0,4,"RidgeGrid");
        yield return Station(session,6,0,"RidgeBend");
        yield return CheckCamera(session);
        InputSystem.RemoveDevice(keyboard);
        Debug.Log("Visual tour complete");Application.Quit(0);
    }
    IEnumerator CheckCamera(RaceSession session){
        float savedDistance=DrivingPreferences.ChaseDistance,savedHeight=DrivingPreferences.ChaseHeight;
        var car=session.Car;var camera=Camera.main.transform;
        foreach(var setting in new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one}){
            DrivingPreferences.ChaseDistance=setting.x;DrivingPreferences.ChaseHeight=setting.y;
            yield return new WaitForSeconds(.85f);
            var pose=car.transform.InverseTransformPoint(camera.position);
            float z=Mathf.Lerp(-7,car.spec.cameraOffset.z,setting.x),y=Mathf.Lerp(3.4f,car.spec.cameraOffset.y,setting.y);
            File.AppendAllText(Path.Combine(output,"capture.txt"),$"Camera {setting.x}/{setting.y} / rear {-pose.z:F2} m / height {pose.y:F2} m"+Environment.NewLine);
            if(Mathf.Abs(pose.z-z)>.15f || Mathf.Abs(pose.y-y)>.15f){
                Debug.LogError("Camera position disagrees with sliders");Application.Quit(2);yield break;
            }
            if(setting==Vector2.zero)yield return Capture(session,"RidgeFarHigh");
        }
        DrivingPreferences.ChaseDistance=savedDistance;DrivingPreferences.ChaseHeight=savedHeight;
    }
    IEnumerator Accelerate(RaceSession session){
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(DrivingPreferences.KeyFor(DrivingAction.Throttle)));
        var timings=new List<float>();
        double start=Time.realtimeSinceStartupAsDouble;
        while(Time.realtimeSinceStartupAsDouble-start<4.0){
            yield return null;
            if(Time.realtimeSinceStartupAsDouble-start>.7)timings.Add(Time.unscaledDeltaTime*1000);
        }
        timings.Sort();
        if(timings.Count>0){
            float median=timings[timings.Count/2],p95=timings[(int)((timings.Count-1)*.95f)];
            File.AppendAllText(Path.Combine(output,"capture.txt"),
                $"Marina acceleration / {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName} / {timings.Count} frames / median {median:F1}ms / p95 {p95:F1}ms / {session.Car.Speed*3.6f:F0} km/h"+Environment.NewLine);
        }
        yield return Capture(session,"MarinaDriving");InputSystem.QueueStateEvent(keyboard,new KeyboardState());
    }
    static IEnumerator Await(RaceSession session,RaceSession.Phase state){
        double deadline=Time.realtimeSinceStartupAsDouble+90;
        while(session.State!=state){
            if(Time.realtimeSinceStartupAsDouble>deadline){
                Debug.LogError("Visual review timed out at "+session.State+" waiting for "+state);
                Application.Quit(2);yield break;
            }
            yield return null;
        }
    }
    IEnumerator Station(RaceSession session,int gate,float advance,string label,int roadSample=-1){
        var course=FindAnyObjectByType<Circuit>();
        var marker=gate==0?course.grid:course.gates[gate];
        var position=marker.position;
        Vector3 forward=marker.forward;
        if(course.mapCenterline!=null && course.mapCenterline.Length>1 && gate!=0 && roadSample<0){
            var line=course.mapCenterline;
            float nearest=float.PositiveInfinity;int closest=0;
            for(int i=0;i<line.Length;i++){
                float distance=(line[i]-marker.position).sqrMagnitude;
                if(distance<nearest){nearest=distance;closest=i;}
            }
            float remaining=Mathf.Abs(advance);int direction=advance<0?-1:1;
            int target=closest;
            for(int i=0;i<line.Length && remaining>0;i++){
                int next=(target+direction+line.Length)%line.Length;
                float step=Vector3.Distance(line[target],line[next]);
                if(remaining<step)break;
                remaining-=step;target=next;
            }
            roadSample=target;
        }
        if(roadSample>=0){
            var road=course.mapCenterline;
            position=road[roadSample];
            forward=(road[(roadSample+1)%road.Length]-road[(roadSample+road.Length-1)%road.Length]).normalized;
        }else position+=forward*advance;
        // Gate heights are sensor heights; place tyres on the road, not on the trigger plane.
        Vector3 normal=marker.up;
        if(Physics.Raycast(position+Vector3.up*9,Vector3.down,out var hit,25,~0,QueryTriggerInteraction.Ignore)){
            position=hit.point;normal=hit.normal;
        }
        var car=session.Car;
        car.ResetDrift();car.Chassis.position=position+normal*.32f;
        car.Chassis.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,normal),normal);
        car.Chassis.linearVelocity=Vector3.zero;car.Chassis.angularVelocity=Vector3.zero;
        yield return new WaitForSeconds(.60f);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(
            DrivingPreferences.KeyFor(DrivingAction.Throttle),DrivingPreferences.KeyFor(DrivingAction.Left)));
        yield return new WaitForSeconds(.12f);
        yield return Capture(session,label);
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
    }

    static IEnumerator Capture(RaceSession session,string label){
        yield return new WaitForEndOfFrame();
        var pixels=ScreenCapture.CaptureScreenshotAsTexture();
        if(!pixels)throw new InvalidOperationException("No presented Unity frame at "+label);
        try{
            File.WriteAllBytes(Path.Combine(output,label+".png"),pixels.EncodeToPNG());
            var panel=session.panel;
            string tyres=string.Join(",",panel.tyreTemperatures.wheels.Select(w=>w.reading.text));
            string state=$"{label} / {session.State} / {pixels.width}x{pixels.height} / GPU {SystemInfo.graphicsDeviceName} / {panel.speed.text} km/h / tyres {panel.tyreTemperatures.gameObject.activeInHierarchy} {tyres} / keys {panel.keyCaps[0].gameObject.activeInHierarchy}";
            File.AppendAllText(Path.Combine(output,"capture.txt"),state+Environment.NewLine);Debug.Log(state);
        }finally{
            Destroy(pixels);
        }
    }
}
}
#endif

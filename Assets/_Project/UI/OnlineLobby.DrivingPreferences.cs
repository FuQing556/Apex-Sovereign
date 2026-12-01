using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Apex {
public sealed partial class OnlineLobby {
    enum SettingsSection { Drive, Keys, Camera, Media }
    Button marinaWeatherButton;
    void CycleMarinaWeather(){
        MarinaWeather.Selected=MarinaWeather.Selected switch {
            MarinaWeather.Mode.Clear=>MarinaWeather.Mode.RainEconomy,
            MarinaWeather.Mode.RainEconomy=>MarinaWeather.Mode.RainDetailed,
            _=>MarinaWeather.Mode.Clear
        };
        RefreshMarinaWeather();
    }
    void RefreshMarinaWeather()=>Caption(marinaWeatherButton,MarinaWeather.Selected switch {
        MarinaWeather.Mode.RainEconomy=>"滨海湾天气  ·  雨夜（轻量）",
        MarinaWeather.Mode.RainDetailed=>"滨海湾天气  ·  雨夜（精细）",
        _=>"滨海湾天气  ·  晴夜"
    });
    RectTransform bindingGroup,cameraGroup,keyDialog;
    Button bindingTab,cameraTab,confirmBinding,cancelBinding,restoreBindings;
    Button[] bindingButtons;
    Text[] boundKeys;
    Text keyQuestion,keyHint,cameraDistance,cameraHeight,distanceEnds,heightEnds;
    Slider distanceSlider,heightSlider;
    int captureAction=-1,captureStart,restoreNavigationFrame=-1;
    Key conflictKey;
    bool restoringKeys,navigationWasEnabled,cameraDirty;
    EventSystem capturedNavigation;
    float cameraSaveTime;
    CarSpec SettingsCar=>race.entries[race.GarageCarIndex].spec;

    void BuildDrivingPreferences(){
        bindingGroup=Group(setupPage,"键位选项");Rect(bindingGroup,0,1,251,-111,654,343);
        bindingButtons=new Button[DrivingPreferences.Count];boundKeys=new Text[bindingButtons.Length];
        for(int i=0;i<bindingButtons.Length;i++){
            int index=i;var action=(DrivingAction)i;
            float x=(i/6)*325,y=(i%6)*43;
            var button=bindingButtons[i]=Button(bindingGroup,"改键 "+DrivingPreferences.Title(action),()=>OpenKeyDialog(index));
            Rect(button,0,1,x,-y,311,39);StyleUtility(button,17);
            var title=button.GetComponentInChildren<Text>();title.text=DrivingPreferences.Title(action);
            Rect(title,0,1,17,0,166,39);title.alignment=TextAnchor.MiddleLeft;
            var key=boundKeys[i]=Label(button.transform,"",18,168,0,121,39);
            key.alignment=TextAnchor.MiddleRight;key.color=DaylightUI.Red;
        }
        restoreBindings=ActionButton(bindingGroup,"恢复默认键位",0,266,183,()=>OpenKeyDialog(-1));StyleUtility(restoreBindings,17);
        var modes=Label(bindingGroup,"升降挡、离合和恢复自动需开启高级驾驶。\n记录标记用于本机遥测，联机客机不写驾驶日志。",16,198,263,438,64);
        modes.color=mint;modes.verticalOverflow=VerticalWrapMode.Overflow;
        RefreshKeyList();
        cameraGroup=Group(setupPage,"追车镜头选项");Rect(cameraGroup,0,1,251,-112,654,331);
        distanceSlider=CameraSlider("跟车距离",0,true,out cameraDistance,out distanceEnds);
        heightSlider=CameraSlider("镜头高度",126,false,out cameraHeight,out heightEnds);
        var original=ActionButton(cameraGroup,"原版镜头",0,265,191,()=>SetCameraPreset(0));StyleUtility(original,18);
        var current=ActionButton(cameraGroup,"新版镜头",207,265,191,()=>SetCameraPreset(1));StyleUtility(current,18);
        BuildKeyDialog();
    }
    void RefreshKeyList(){
        for(int i=0;i<boundKeys.Length;i++)boundKeys[i].text=DrivingPreferences.Label((DrivingAction)i);
    }
    Slider CameraSlider(string title,int top,bool distance,out Text reading,out Text ends){
        var heading=Label(cameraGroup,title,24,0,top,325,36);DaylightUI.Title(heading,24);
        reading=Label(cameraGroup,"",22,350,top,282,36);reading.alignment=TextAnchor.MiddleRight;reading.color=scarlet;
        var body=Group(cameraGroup,title+"滑块");Rect(body,0,1,0,-top-38,635,39);
        var hit=body.gameObject.AddComponent<Image>();hit.color=Color.clear;
        var slider=body.gameObject.AddComponent<Slider>();slider.direction=Slider.Direction.RightToLeft;
        var track=Group(body,"滑轨");Stretch(track);track.offsetMin=new Vector2(12,16);track.offsetMax=new Vector2(-12,-16);
        var rail=track.gameObject.AddComponent<Image>();rail.color=new Color32(188,170,145,255);rail.raycastTarget=false;
        var fill=Group(track,"行程");Stretch(fill);var red=fill.gameObject.AddComponent<Image>();red.color=scarlet;red.raycastTarget=false;
        var range=Group(body,"手柄行程");Stretch(range);range.offsetMin=new Vector2(12,4);range.offsetMax=new Vector2(-12,-4);
        var handle=Group(range,"手柄");handle.sizeDelta=new Vector2(19,0);handle.pivot=new Vector2(.5f,.5f);
        var handleInk=handle.gameObject.AddComponent<Image>();handleInk.color=ink;
        slider.targetGraphic=handleInk;slider.fillRect=fill;slider.handleRect=handle;
        slider.onValueChanged.AddListener(value=>{
            if(distance)DrivingPreferences.ChaseDistance=value;else DrivingPreferences.ChaseHeight=value;
            cameraDirty=true;cameraSaveTime=Time.unscaledTime+.45f;RefreshCamera();
        });
        ends=Label(cameraGroup,"",16,0,top+77,300,35);ends.color=mint;
        var far=Label(cameraGroup,distance?"远  7.00 米":"高  3.40 米",16,326,top+77,308,35);
        far.alignment=TextAnchor.MiddleRight;far.color=mint;
        return slider;
    }
    void SetCameraPreset(float value){
        DrivingPreferences.ChaseDistance=value;DrivingPreferences.ChaseHeight=value;
        cameraDirty=true;RefreshCamera();SaveCamera();
    }
    void RefreshCamera(){
        var offset=SettingsCar.cameraOffset;
        float near=-offset.z,low=offset.y;
        float distance=DrivingPreferences.ChaseDistance,height=DrivingPreferences.ChaseHeight;
        distanceSlider.SetValueWithoutNotify(distance);heightSlider.SetValueWithoutNotify(height);
        cameraDistance.text=$"{Mathf.Lerp(7,near,distance):F2} 米";
        cameraHeight.text=$"{Mathf.Lerp(3.4f,low,height):F2} 米";
        distanceEnds.text=$"近  {near:F2} 米";
        heightEnds.text=$"低  {low:F2} 米";
    }
    void SaveCamera(){if(cameraDirty){PlayerPrefs.Save();cameraDirty=false;}}
    void BuildKeyDialog(){
        keyDialog=Group(setupPage,"键位确认");Stretch(keyDialog);
        keyDialog.gameObject.AddComponent<Image>().color=new Color(.10f,.08f,.06f,.62f);
        var dialog=Group(keyDialog,"按键");Rect(dialog,.5f,.5f,0,0,585,237);
        DaylightUI.Page(dialog.gameObject.AddComponent<Image>());
        keyQuestion=Label(dialog,"",25,27,18,532,63);DaylightUI.Title(keyQuestion,26);
        keyHint=Label(dialog,"",18,27,83,530,73);keyHint.verticalOverflow=VerticalWrapMode.Overflow;
        cancelBinding=ActionButton(dialog,"取消",29,170,172,CloseKeyDialog);StyleUtility(cancelBinding,19);
        confirmBinding=ActionButton(dialog,"确定",317,170,238,ConfirmKeyChange);StyleTicket(confirmBinding,scarlet,paper,19);
        keyDialog.gameObject.SetActive(false);
    }
    void OpenKeyDialog(int action){
        captureAction=action;restoringKeys=action<0;conflictKey=Key.None;captureStart=Time.frameCount;
        keyDialog.SetAsLastSibling();keyDialog.gameObject.SetActive(true);
        keyQuestion.text=restoringKeys?"恢复全部默认键位？":"为「"+DrivingPreferences.Title((DrivingAction)action)+"」设置按键";
        keyHint.text=restoringKeys?"将恢复这 12 项键盘操作。":"按下新键，或按 Esc 取消。";
        confirmBinding.gameObject.SetActive(restoringKeys);Caption(confirmBinding,"恢复默认键位");
        restoreNavigationFrame=-1;
        if(!capturedNavigation && EventSystem.current){
            capturedNavigation=EventSystem.current;navigationWasEnabled=capturedNavigation.sendNavigationEvents;
            capturedNavigation.sendNavigationEvents=false;
        }
        if(capturedNavigation)capturedNavigation.SetSelectedGameObject(null);
    }
    void ConfirmKeyChange(){
        if(restoringKeys)DrivingPreferences.RestoreKeys();
        else if(captureAction>=0 && conflictKey!=Key.None)DrivingPreferences.TryAssign((DrivingAction)captureAction,conflictKey,true);
        else return;
        FinishKeyChange();
    }
    void FinishKeyChange(){
        RefreshKeyList();p.RefreshBindings(SettingsCar);CloseKeyDialog();
    }
    void CloseKeyDialog(){
        keyDialog.gameObject.SetActive(false);
        if(bindingGroup.gameObject.activeInHierarchy){
            var focus=captureAction<0?restoreBindings:bindingButtons[captureAction];
            if(capturedNavigation)capturedNavigation.SetSelectedGameObject(focus.gameObject);
        }
        captureAction=-1;conflictKey=Key.None;restoringKeys=false;restoreNavigationFrame=Time.frameCount;
    }
    void RestoreNavigation(){
        if(capturedNavigation)capturedNavigation.sendNavigationEvents=navigationWasEnabled;
        capturedNavigation=null;restoreNavigationFrame=-1;
    }
    void OnDisable(){
        if(keyDialog && keyDialog.gameObject.activeSelf)CloseKeyDialog();
        RestoreNavigation();SaveCamera();
    }
    void Update(){
        if(cameraDirty && Time.unscaledTime>=cameraSaveTime)SaveCamera();
        if(restoreNavigationFrame>=0 && Time.frameCount>restoreNavigationFrame)RestoreNavigation();
        if(!keyDialog || !keyDialog.gameObject.activeSelf)return;
        if(!keyDialog.gameObject.activeInHierarchy){CloseKeyDialog();return;}
        var keyboard=Keyboard.current;
        if(keyboard==null || Time.frameCount==captureStart)return;
        if(keyboard.escapeKey.wasPressedThisFrame){CloseKeyDialog();return;}
        if(restoringKeys || captureAction<0)return;
        foreach(var control in keyboard.allKeys){
            if(!control.wasPressedThisFrame)continue;
            var key=control.keyCode;var action=(DrivingAction)captureAction;
            conflictKey=Key.None;confirmBinding.gameObject.SetActive(false);
            if(!DrivingPreferences.CanAssign(key)){
                keyHint.text="这个系统键无法分配。按其他键，或按 Esc 取消。";return;
            }
            if(DrivingPreferences.TryAssign(action,key,false)){FinishKeyChange();return;}
            var other=(DrivingAction)DrivingPreferences.Owner(key);conflictKey=key;
            keyHint.text=$"{DrivingPreferences.KeyLabel(key)} 已用于「{DrivingPreferences.Title(other)}」。交换后，它将改用 {DrivingPreferences.Label(action)}。也可以按其他键重选。";
            confirmBinding.gameObject.SetActive(true);Caption(confirmBinding,"交换两个按键");
            return;
        }
    }
}
}

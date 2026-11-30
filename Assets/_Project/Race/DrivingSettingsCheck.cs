#if APEX_VISUAL_CHECK
using System;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Apex {
internal static class DrivingSettingsCheck {
    static Button Button(Transform root,string name)=>root.GetComponentsInChildren<Button>()
        .Single(b=>b.name==name && b.IsInteractable());
    static void Click(Transform root,string name)=>Button(root,name).onClick.Invoke();
    static void Check(bool result,string description){
        if(!result)throw new InvalidOperationException("Driving settings verification: "+description);
    }
    static IEnumerator Hold(Keyboard keyboard,params Key[] keys){
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
        yield return null;yield return null;
    }
    public static IEnumerator Run(RaceSession session,Keyboard keyboard,string captureDirectory){
        const string bindings="Apex.Driving.Keys.v1",distance="Apex.Chase.Distance",height="Apex.Chase.Height";
        bool hadKeys=PlayerPrefs.HasKey(bindings),hadDistance=PlayerPrefs.HasKey(distance),hadHeight=PlayerPrefs.HasKey(height);
        string oldKeys=PlayerPrefs.GetString(bindings);
        float oldDistance=DrivingPreferences.ChaseDistance,oldHeight=DrivingPreferences.ChaseHeight;
        var panel=session.panel;var settings=panel.settings.transform;
        var dialog=settings.GetComponentsInChildren<RectTransform>(true).Single(t=>t.name=="键位确认");
        try {
            panel.openSettings.onClick.Invoke();
            yield return null;
            Check(settings.gameObject.activeInHierarchy,"settings did not open");
            Click(settings,"操作键位");
            Click(settings,"恢复默认键位");Click(dialog,"确定");
            Click(settings,"改键 油门");yield return Hold(keyboard,Key.K);
            Check(!dialog.gameObject.activeSelf && DrivingPreferences.KeyFor(DrivingAction.Throttle)==Key.K,"non-conflicting key assignment");
            var driver=new LocalDriver(session.entries[session.GarageCarIndex]);
            driver.Capture();Check(driver.Input.forward,"held K did not reach LocalDriver");
            yield return Hold(keyboard,Key.W);driver.Capture();Check(!driver.Input.forward,"original W still drives");
            yield return Hold(keyboard);
            DrivingPreferences.Reload();
            Check(DrivingPreferences.KeyFor(DrivingAction.Throttle)==Key.K,"key did not survive preference reload");

            Click(settings,"改键 油门");yield return Hold(keyboard,Key.A);
            Check(dialog.gameObject.activeInHierarchy && DrivingPreferences.KeyFor(DrivingAction.Left)==Key.A,"conflict did not wait for confirmation");
            yield return Hold(keyboard,Key.Escape);
            Check(!dialog.gameObject.activeSelf && DrivingPreferences.KeyFor(DrivingAction.Throttle)==Key.K,"Escape failed to cancel conflict");
            yield return Hold(keyboard);
            Click(settings,"改键 油门");yield return Hold(keyboard,Key.A);
            Click(dialog,"确定");
            Check(DrivingPreferences.KeyFor(DrivingAction.Throttle)==Key.A && DrivingPreferences.KeyFor(DrivingAction.Left)==Key.K,"confirmed swap");
            yield return Hold(keyboard);
            ScreenCapture.CaptureScreenshot(Path.Combine(captureDirectory,"Settings.png"));
            yield return null;yield return null;
            Click(settings,"恢复默认键位");Click(dialog,"确定");
            Check(DrivingPreferences.KeyFor(DrivingAction.Throttle)==Key.W && DrivingPreferences.KeyFor(DrivingAction.Left)==Key.A,"restore defaults");
            Click(settings,"追车镜头");
            var sliders=settings.GetComponentsInChildren<Slider>();
            var dolly=sliders.Single(s=>s.name=="跟车距离滑块");var rise=sliders.Single(s=>s.name=="镜头高度滑块");
            Click(settings,"原版镜头");Check(dolly.value==0 && rise.value==0,"original preset");
            Click(settings,"新版镜头");Check(dolly.value==1 && rise.value==1,"new preset");
            dolly.value=.25f;Check(rise.value==1,"distance altered height");
            rise.value=.75f;Check(dolly.value==.25f,"height altered distance");
            ScreenCapture.CaptureScreenshot(Path.Combine(captureDirectory,"CameraSettings.png"));
            yield return null;yield return null;
            panel.backFromSettings.onClick.Invoke();yield return null;
            Check(panel.garage.activeInHierarchy && !settings.gameObject.activeInHierarchy,"did not return to lobby");
            DrivingPreferences.Reload();
            Check(DrivingPreferences.ChaseDistance==.25f && DrivingPreferences.ChaseHeight==.75f,"camera settings did not persist");
            Debug.Log("Driving settings passed: local driver rebind, conflict cancel, confirmed swap, defaults, independent sliders, persistent reload, lobby return.");
        } finally {
            if(hadKeys)PlayerPrefs.SetString(bindings,oldKeys);else PlayerPrefs.DeleteKey(bindings);
            if(hadDistance)PlayerPrefs.SetFloat(distance,oldDistance);else PlayerPrefs.DeleteKey(distance);
            if(hadHeight)PlayerPrefs.SetFloat(height,oldHeight);else PlayerPrefs.DeleteKey(height);
            PlayerPrefs.Save();DrivingPreferences.Reload();panel.RefreshBindings(session.entries[session.GarageCarIndex].spec);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        }
    }
    public static void VerifyRanking(SessionPanel panel){
        var labels=panel.hud.GetComponentsInChildren<TMP_Text>().Where(t=>t.name=="车手").ToArray();
        Check(labels.Length==3,"expected three active ranking rows");
        Canvas.ForceUpdateCanvases();
        foreach(var label in labels){
            label.ForceMeshUpdate();var info=label.textInfo;
            int visible=info.characterInfo.Take(info.characterCount).Count(c=>c.isVisible);
            Check(visible>=2 && !label.canvasRenderer.cull && label.canvasRenderer.GetInheritedAlpha()>.5f,
                $"rank row emitted no readable name: {label.text}, characters={visible}, height={label.rectTransform.rect.height}");
            Debug.Log($"Ranking row visible: {label.text} ({visible} glyphs, {info.meshInfo.Sum(m=>m.vertexCount)} vertices)");
        }
    }
}
}
#endif

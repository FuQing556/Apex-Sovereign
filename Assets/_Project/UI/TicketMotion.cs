using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Apex {
[DisallowMultipleComponent]
public sealed class TicketMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler {
    Button button;
    RectTransform corner;
    Image underline;
    Coroutine motion;
    bool hover,pressed,focused,current;
    float weight;

    internal static TicketMotion Attach(Button owner,Color accent) {
        if(!owner.TryGetComponent<TicketMotion>(out var feedback))feedback=owner.gameObject.AddComponent<TicketMotion>();
        feedback.button=owner;
        if(!feedback.corner) {
            var existing=owner.transform.Find("焦点指示") as RectTransform;
            if(!existing) {
                existing=new GameObject("焦点指示",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
                existing.SetParent(owner.transform,false);
            }
            feedback.corner=existing;feedback.underline=existing.GetComponent<Image>();
            existing.anchorMin=new Vector2(.20f,0);existing.anchorMax=new Vector2(.80f,0);
            existing.pivot=new Vector2(.5f,0);existing.offsetMin=new Vector2(0,3);existing.offsetMax=new Vector2(0,5.6f);
            feedback.underline.raycastTarget=false;
        }
        feedback.underline.color=accent;feedback.Paint();
        return feedback;
    }
    internal void Current(bool active) {
        if(current==active)return;current=active;Refresh();
    }
    void Refresh(){
        if(!isActiveAndEnabled)return;
        if(motion!=null)StopCoroutine(motion);
        motion=StartCoroutine(Animate());
    }
    IEnumerator Animate(){
        float target=button && button.IsInteractable() && (hover||focused||current)?1:0;
        float scale=button && button.IsInteractable() && pressed?.978f:1;
        while(Mathf.Abs(weight-target)>.002f || Mathf.Abs(transform.localScale.x-scale)>.0003f) {
            float step=1-Mathf.Exp(-Time.unscaledDeltaTime*27);
            weight=Mathf.Lerp(weight,target,step);
            transform.localScale=Vector3.one*Mathf.Lerp(transform.localScale.x,scale,step);
            Paint();yield return null;
        }
        weight=target;transform.localScale=Vector3.one*scale;Paint();motion=null;
    }
    void Paint(){
        if(!underline)return;
        underline.enabled=weight>.012f && button && button.IsInteractable();
        if(underline.enabled)corner.localScale=new Vector3(Mathf.Lerp(.12f,1,weight),1,1);
    }
    void OnEnable(){weight=current?1:0;Paint();}
    void OnDisable(){if(motion!=null)StopCoroutine(motion);motion=null;hover=pressed=focused=false;weight=current?1:0;Paint();transform.localScale=Vector3.one;}
    public void OnPointerEnter(PointerEventData e){hover=true;Refresh();}
    public void OnPointerExit(PointerEventData e){hover=false;Refresh();}
    public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left){pressed=true;Refresh();}}
    public void OnPointerUp(PointerEventData e){pressed=false;Refresh();}
    public void OnSelect(BaseEventData e){focused=true;Refresh();}
    public void OnDeselect(BaseEventData e){focused=false;Refresh();}
}
}

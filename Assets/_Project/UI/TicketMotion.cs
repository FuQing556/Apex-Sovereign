using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Apex {
public sealed class TicketMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler {
    bool hover,pressed,focus;
    Button button;
    void Awake(){button=GetComponent<Button>();}
    void OnDisable(){hover=pressed=focus=false;transform.localScale=Vector3.one;}
    void Update(){
        float end=!button.IsInteractable()?1:pressed?.975f:hover||focus?1.025f:1;
        float scale=transform.localScale.x;
        if(Mathf.Abs(scale-end)<.0001f)return;
        transform.localScale=Vector3.one*Mathf.MoveTowards(scale,end,Time.unscaledDeltaTime*.5f);
    }
    public void OnPointerEnter(PointerEventData e){hover=true;}
    public void OnPointerExit(PointerEventData e){hover=false;}
    public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)pressed=true;}
    public void OnPointerUp(PointerEventData e){pressed=false;}
    public void OnSelect(BaseEventData e){focus=true;}
    public void OnDeselect(BaseEventData e){focus=false;}
}
}

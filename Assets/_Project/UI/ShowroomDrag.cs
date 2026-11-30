using UnityEngine;
using UnityEngine.EventSystems;

namespace Apex {
public sealed class ShowroomDrag : MonoBehaviour, IDragHandler {
    public RaceSession session;
    public void OnDrag(PointerEventData e){
        if(e.button==PointerEventData.InputButton.Left)session.OrbitGarageCar(e.delta);
    }
}
}

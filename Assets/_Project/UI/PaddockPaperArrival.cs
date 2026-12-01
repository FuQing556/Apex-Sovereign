using System.Collections;
using UnityEngine;

namespace Apex {
[DisallowMultipleComponent,RequireComponent(typeof(CanvasGroup))]
public sealed class PaddockPaperArrival : MonoBehaviour {
    CanvasGroup group;
    Coroutine arrival;
    void OnEnable() {
        if(!group)group=GetComponent<CanvasGroup>();
        arrival=StartCoroutine(Reveal());
    }
    IEnumerator Reveal() {
        const float seconds=.14f;
        float elapsed=0;
        while(elapsed<seconds) {
            float remaining=1-elapsed/seconds;
            group.alpha=1-.40f*remaining*remaining;
            yield return null;elapsed+=Time.unscaledDeltaTime;
        }
        group.alpha=1;arrival=null;
    }
    void OnDisable() {
        if(arrival!=null)StopCoroutine(arrival);
        arrival=null;if(group)group.alpha=1;
    }
}
}

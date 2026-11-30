using UnityEngine;
namespace Apex {
public class Showroom:MonoBehaviour {
    public Transform display,bench;
    public Vector3 overviewEye=new(3.25f,1.45f,3.65f),overviewTarget=new(0,.56f,0);
    public Vector3 wheelEye=new(2.85f,.94f,-2.2f),wheelTarget=new(.67f,.42f,-1.06f);
    public Vector3 benchEyeOffset=new(.72f,.42f,.85f);
    GameObject sample;
    Camera view;
    Vector3 eye,target;
    RectTransform panel;
    Canvas canvas;
    bool inspecting,framed;
    float yaw,pitch;
    public void Inspect(bool enable){
        if(enable && !inspecting){
            var offset=overviewEye-overviewTarget;
            yaw=Mathf.Atan2(offset.x,offset.z)*Mathf.Rad2Deg;
            pitch=Mathf.Asin(offset.normalized.y)*Mathf.Rad2Deg;
        }
        inspecting=enable;
    }
    public void Orbit(Vector2 pixels){
        if(!inspecting)return;
        float sensitivity=210f/Mathf.Max(1,Screen.height);
        yaw=Mathf.Repeat(yaw-pixels.x*sensitivity,360);
        pitch=Mathf.Clamp(pitch-pixels.y*sensitivity,4,26);
    }
    public void Present(bool workshop,bool axle,WorkshopCatalog.Part part,RectTransform dock){
        if(sample){sample.SetActive(false);Destroy(sample);}
        panel=dock;canvas=dock.GetComponentInParent<Canvas>().rootCanvas;view=Camera.main;
        eye=overviewEye;target=overviewTarget;
        if(workshop && axle && bench){
            sample=Instantiate(part.displayModel,bench,false);
            target=bench.position+Vector3.up*.14f;eye=target+benchEyeOffset*.64f;
        }else if(workshop){eye=wheelEye;target=wheelTarget;}
        if(workshop)Inspect(false);
        if(!framed)Frame();
    }
    void LateUpdate()=>Frame();
    void Frame(){
        if(!view || !panel)return;
        var rt=panel.rect;
        var uiCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
        var edge=RectTransformUtility.WorldToScreenPoint(uiCamera,panel.TransformPoint(new Vector3(rt.xMax,rt.yMax)));
        var viewport=view.pixelRect;
        bool narrow=viewport.width<viewport.height;
        bool bottom=panel.pivot==new Vector2(.5f,0);
        float x=narrow || bottom?.5f:Mathf.Lerp(Mathf.Clamp01((edge.x-viewport.x)/viewport.width),1,.425f);
        float y=narrow || bottom?Mathf.Lerp(Mathf.Clamp01((edge.y-viewport.y)/viewport.height),1,.48f):.49f;
        var vantage=eye;
        if(inspecting){
            var orbit=Quaternion.Euler(-pitch,yaw,0)*Vector3.forward;
            vantage=target+orbit*(overviewEye-overviewTarget).magnitude;
            x=.5f;y=narrow?.64f:.57f;
        }
        float tangent=Mathf.Tan(.5f*view.fieldOfView*Mathf.Deg2Rad);
        var ray=new Vector3((2*x-1)*view.aspect*tangent,(2*y-1)*tangent,1);
        float distanceScale=narrow?Mathf.Max(1.45f,1.05f/view.aspect):Mathf.Max(1,1.56f/view.aspect);
        var position=target+(vantage-target)*distanceScale;
        var rotation=Quaternion.LookRotation(target-position)*Quaternion.FromToRotation(ray,Vector3.forward);
        rotation=Quaternion.LookRotation(rotation*Vector3.forward,Vector3.up);
        float blend=framed?1-Mathf.Exp(-13f*Time.unscaledDeltaTime):1;
        view.transform.SetPositionAndRotation(Vector3.Lerp(view.transform.position,position,blend),Quaternion.Slerp(view.transform.rotation,rotation,blend));
        framed=true;
    }
}
}

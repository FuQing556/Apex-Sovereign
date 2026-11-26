using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Apex {
public sealed class RoomCarPreview : MonoBehaviour {
    RawImage image;
    RenderTexture texture;
    RaceSession race;
    string model;
    int skin,wheel;
    bool dirty;
    public void Bind(RaceSession session,RaceSeat seat){
        if(!image)image=GetComponent<RawImage>();
        image.enabled=seat!=null;
        if(seat==null || (model==seat.car && skin==seat.skin && wheel==seat.wheel && texture))return;
        race=session;model=seat.car;skin=seat.skin;wheel=seat.wheel;dirty=true;
    }
    void LateUpdate(){
        if(!dirty || !image.enabled)return;
        dirty=false;
        var prefab=System.Array.Find(race.entries,c=>c.spec.name==model);
        if(!prefab)return;
        var stage=new GameObject("房间车辆预览");
        stage.transform.position=new Vector3(0,-4000,0);
        try{
            var body=Instantiate(prefab.spec.body,stage.transform,false);
            int paint=Mathf.Max(skin,0);
            race.RoomLivery(paint,model).Apply(body,paint==0);
            var mounts=body.GetComponentInChildren<WorkshopMounts>();
            if(mounts)mounts.Fit(race.panel.catalog.wheels[wheel]);
            foreach(var t in body.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;
            var renderers=body.GetComponentsInChildren<Renderer>();
            var bounds=new Bounds(body.transform.position,Vector3.zero);
            foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            var view=new GameObject("预览相机");view.transform.SetParent(stage.transform,false);
            var camera=view.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<30;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.078f,.115f,.14f);
            camera.orthographic=true;camera.orthographicSize=Mathf.Max(1,bounds.extents.z*.68f);
            camera.nearClipPlane=.1f;camera.farClipPlane=30;
            view.transform.position=bounds.center+new Vector3(6,2.6f,7);
            view.transform.LookAt(bounds.center);
            var lightObject=new GameObject("预览灯");lightObject.transform.SetParent(stage.transform,false);
            var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.intensity=2.2f;
            light.cullingMask=1<<30;light.transform.rotation=Quaternion.Euler(45,-140,0);
            if(!texture){texture=new RenderTexture(384,196,24){name="车位预览"};texture.Create();image.texture=texture;}
            camera.aspect=(float)texture.width/texture.height;
            RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=texture});
        }finally{stage.SetActive(false);Destroy(stage);}
    }
    void OnDestroy(){if(texture){texture.Release();Destroy(texture);}}
}
}

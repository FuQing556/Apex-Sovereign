using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Apex {
// Track geometry is already resident after additive loading. Submit the visible meshes,
// sky, materials and their variants to the same renderer the race will actually use.
sealed class StartingGridViews : MonoBehaviour {
    static readonly float[] ApproachMetres={-2,65,-65,150,-150};

#if UNITY_EDITOR
    Camera presentation;
    SessionPanel panel;
    bool compilingSynchronously,previousPolicy,presented;
    int policyFrame;

    void TakeCompilerPolicy(){
        if(compilingSynchronously)return;
        previousPolicy=UnityEditor.ShaderUtil.allowAsyncCompilation;
        UnityEditor.ShaderUtil.allowAsyncCompilation=false;
        policyFrame=Time.frameCount;
        compilingSynchronously=true;
    }
    void RestoreCompilerPolicy(){
        if(!compilingSynchronously)return;
        UnityEditor.ShaderUtil.allowAsyncCompilation=previousPolicy;
        compilingSynchronously=false;
    }
    void BeginCamera(ScriptableRenderContext context,Camera cam){
        if(cam==presentation && !cam.targetTexture)TakeCompilerPolicy();
    }
    void EndCamera(ScriptableRenderContext context,Camera cam){
        if(cam==presentation && !cam.targetTexture)presented=true;
    }
    void OnEnable(){
        RenderPipelineManager.beginCameraRendering+=BeginCamera;
        RenderPipelineManager.endCameraRendering+=EndCamera;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload+=RestoreCompilerPolicy;
    }
    void OnDisable(){
        RenderPipelineManager.beginCameraRendering-=BeginCamera;
        RenderPipelineManager.endCameraRendering-=EndCamera;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload-=RestoreCompilerPolicy;
        RestoreCompilerPolicy();
    }
    void Update(){
        // Screen-space overlays can be drawn after the camera callback. Restore on the next
        // tick, including if the Game View was hidden and never actually drew this frame.
        if(policyFrame!=Time.frameCount)RestoreCompilerPolicy();
        if(presented){
            // A room abort may already have replaced the race cover with the garage cover.
            if(panel && panel.hud.activeInHierarchy)panel.loading.SetActive(false);
            enabled=false;Destroy(this);
        }
    }
#endif
    public static IEnumerator PresentHud(Camera chase,SessionPanel panel){
#if UNITY_EDITOR
        if(chase && !Application.isBatchMode && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null){
            var first=chase.gameObject.AddComponent<StartingGridViews>();
            first.presentation=chase;first.panel=panel;
            first.TakeCompilerPolicy();
            Canvas.ForceUpdateCanvases();
            var warmed=new System.Collections.Generic.HashSet<Material>();
            foreach(var graphic in panel.hud.GetComponentsInChildren<UnityEngine.UI.Graphic>()){
                var material=graphic.materialForRendering;
                if(!material || !warmed.Add(material) || material.passCount==0)continue;
                if(!UnityEditor.ShaderUtil.IsPassCompiled(material,0))
                    UnityEditor.ShaderUtil.CompilePass(material,0,true);
            }
            // Offscreen renders cannot compile the screen overlay in its final backbuffer pass.
            // A minimized editor has no presented frames; leave its camera guard armed until visible.
            double limit=Time.realtimeSinceStartupAsDouble+.5;
            do{yield return null;}
            while(first && !first.presented && Application.isFocused && Time.realtimeSinceStartupAsDouble<limit);
            yield break;
        }
#endif
        yield return null;
        if(panel && panel.hud.activeInHierarchy)panel.loading.SetActive(false);
    }

    public static void DrawStartingFrame(Camera chase){
        if(!chase || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
#if UNITY_EDITOR
        // Unity can otherwise draw its cyan placeholder on this and subsequent countdown frames.
        // Limit synchronous compilation to this one view, behind the loading sheet.
        bool previous=UnityEditor.ShaderUtil.allowAsyncCompilation;
        UnityEditor.ShaderUtil.allowAsyncCompilation=false;
        try{Draw(chase,512);}
        finally{UnityEditor.ShaderUtil.allowAsyncCompilation=previous;}
#else
        Draw(chase,512);
#endif
    }

    static void Draw(Camera camera,int width){
        int height=Mathf.Max(1,Mathf.RoundToInt(width/Mathf.Max(.1f,camera.aspect)));
        var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
        try{
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
            if(RenderPipeline.SupportsRenderRequest(camera,request))
                RenderPipeline.SubmitRenderRequest(camera,request);
        }finally{RenderTexture.ReleaseTemporary(target);}
    }

    public static IEnumerator WarmApproaches(RaceSession race,Circuit course,RoadLayout layout,Camera chase){
        if(!chase || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)yield break;
        // Marina stores baked samples; Ridge stores a spline. Both use course-local coordinates.
        var samples=course.mapCenterline;
        if(samples==null || samples.Length<2){
            if(!layout || layout.knots==null || layout.knots.Length<2 || layout.samplesPerSpan<=0)yield break;
            samples=new Vector3[layout.knots.Length*layout.samplesPerSpan];
            for(int i=0;i<samples.Length;i++)
                samples[i]=layout.Sample(i/layout.samplesPerSpan,(i%layout.samplesPerSpan)/(float)layout.samplesPerSpan);
        }
        Vector3 start=course.transform.InverseTransformPoint(race.Car.transform.position);
        int nearest=0;
        for(int i=1;i<samples.Length;i++)
            if((samples[i]-start).sqrMagnitude<(samples[nearest]-start).sqrMagnitude)nearest=i;
        var probeObject=new GameObject("Starting grid approach prewarm");
        probeObject.transform.SetParent(course.transform,false);
        var probe=probeObject.AddComponent<Camera>();
        probe.CopyFrom(chase);probe.enabled=false;
        probe.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        // Keep the presentable view and audio listener stationary. One cheap offscreen view at a time.
        var interval=new WaitForSeconds(.28f);
        float height=Mathf.Max(1,Vector3.Dot(chase.transform.position-course.transform.TransformPoint(samples[nearest]),Vector3.up));
        try{
            foreach(float metres in ApproachMetres){
                yield return interval;
                if(race.State!=RaceSession.Phase.Countdown)yield break;
                int sign=metres>0?1:-1;
                int current=nearest;
                float remaining=Mathf.Abs(metres);
                for(int n=0;n<samples.Length;n++){
                    int next=(current+sign+samples.Length)%samples.Length;
                    Vector3 a=course.transform.TransformPoint(samples[current]);
                    Vector3 b=course.transform.TransformPoint(samples[next]);
                    Vector3 delta=b-a;
                    float length=delta.magnitude;
                    if(length>.001f && remaining<=length){
                        var direction=delta/length;
                        probe.transform.SetPositionAndRotation(a+direction*remaining+Vector3.up*height,Quaternion.LookRotation(direction));
                        Draw(probe,256);
                        break;
                    }
                    current=next;remaining-=length;
                }
            }
        }finally{
            if(probeObject)Object.Destroy(probeObject);
        }
    }
}
}

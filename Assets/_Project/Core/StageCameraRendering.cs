using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Apex {
    static class StageCameraRendering {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register(){
            SceneManager.sceneLoaded-=ConfigureStage;
            SceneManager.sceneLoaded+=ConfigureStage;
        }

        static void ConfigureStage(Scene scene, LoadSceneMode mode){
            foreach(var camera in Camera.allCameras){
                if(camera.gameObject.scene!=scene || camera.targetTexture || !camera.CompareTag("MainCamera"))
                    continue;
                var data=camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing=true;
                data.antialiasing=QualitySettings.GetQualityLevel()==0
                    ? AntialiasingMode.FastApproximateAntialiasing
                    : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality=AntialiasingQuality.High;
            }
        }
    }
}

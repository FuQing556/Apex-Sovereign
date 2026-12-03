using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Apex {
    // Sample the shared race clock so a guest, a spectator and the leader see the same sky.
    public sealed class RidgeDawn : MonoBehaviour {
        static readonly int Phase = Shader.PropertyToID("_ApexRidgeDawn");
        static readonly int SunDirection = Shader.PropertyToID("_ApexRidgeSun");
        static readonly Color NightFog = new(.072f,.101f,.155f);
        static readonly Color Moon = new(.57f,.68f,.91f);
        Light keyLight;
        ReflectionProbe[] localProbes;
        RidgeAirspace airspace;
        float lastSample = -1;
        public float LampStrength { get; private set; } = 1;

        public void Bind(Circuit track) {
            if(TryGetComponent<Camera>(out var camera))camera.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
            foreach(var root in track.gameObject.scene.GetRootGameObjects()){
                foreach(var light in root.GetComponentsInChildren<Light>())
                    if(light.type==LightType.Directional){keyLight=light;break;}
                if(keyLight)break;
            }
            localProbes=track.GetComponentsInChildren<ReflectionProbe>();
            airspace=track.GetComponent<RidgeAirspace>();
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.fogStartDistance=155;
            RenderSettings.fogEndDistance=2280;
            Sample(0);
        }

        static float Rise(float start, float end, float seconds) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,seconds));

        public void Sample(float raceSeconds) {
            float seconds=Mathf.Clamp(raceSeconds,30,104);
            if(Mathf.Abs(seconds-lastSample)<.08f)return;
            lastSample=seconds;
            // High clouds see the sun first. Broad skylight lags their eastern glow.
            float ember=Rise(30,60,seconds);
            float daylight=Rise(46,104,seconds);
            float solarElevation=Mathf.Lerp(-7,19.5f,Mathf.InverseLerp(36,104,seconds));
            float directStrength=Rise(0,16,solarElevation);
            // The terrain's per-vertex horizon survey uses this exact ENE bearing.
            Vector3 direct=Quaternion.Euler(-solarElevation,64,0)*Vector3.forward;
            Shader.SetGlobalVector(Phase,new Vector4(1,daylight,ember,directStrength));
            Shader.SetGlobalVector(SunDirection,direct);
            RenderSettings.fogColor=Color.Lerp(Color.Lerp(NightFog,new Color(.235f,.164f,.213f),ember),new Color(.74f,.535f,.49f),daylight);
            // Open sky still fills the sheltered faces with cool grey. The low sun
            // and warm valley air supply colour on the illuminated side.
            RenderSettings.ambientSkyColor=Color.Lerp(new Color(.19f,.24f,.34f),new Color(.62f,.65f,.73f),daylight);
            RenderSettings.ambientEquatorColor=Color.Lerp(Color.Lerp(new Color(.105f,.14f,.21f),new Color(.235f,.177f,.215f),ember),new Color(.53f,.50f,.54f),daylight);
            RenderSettings.ambientGroundColor=Color.Lerp(new Color(.052f,.068f,.10f),new Color(.269f,.27f,.29f),daylight);
            float dayReflection=Mathf.Lerp(.095f,.59f,daylight);
            RenderSettings.reflectionIntensity=dayReflection;
            foreach(var probe in localProbes)probe.intensity=dayReflection;
            if(keyLight){
                // The crescent in the night panorama appears at SSE after the
                // sky material's rotation. The eastern sun takes over at dawn.
                float takeover=Rise(32,54,seconds);
                float azimuth=Mathf.LerpAngle(169,64,takeover);
                float altitude=Mathf.Lerp(15,Mathf.Max(.1f,solarElevation),takeover);
                keyLight.transform.rotation=Quaternion.LookRotation(-(Quaternion.Euler(-altitude,azimuth,0)*Vector3.forward));
                keyLight.color=Color.Lerp(Moon,Color.Lerp(new Color(1,.40f,.20f),new Color(1,.72f,.50f),directStrength),takeover);
                keyLight.intensity=.095f*(1-takeover)+1.34f*directStrength;
                keyLight.shadowStrength=Mathf.Lerp(.48f,.78f,directStrength);
            }
            LampStrength=Mathf.Lerp(1,.08f,daylight);
            if(airspace)airspace.SetCourseLampStrength(1-daylight);
        }

        void OnDisable() {
            Shader.SetGlobalVector(Phase,Vector4.zero);
            Shader.SetGlobalVector(SunDirection,Vector4.zero);
            lastSample=-1;
        }
    }
}

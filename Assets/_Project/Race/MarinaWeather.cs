using System.Collections.Generic;
using UnityEngine;

namespace Apex {
// Weather is a local visual preference, so time trials and network wheel physics
// use the same surface settings in both conditions.
[DisallowMultipleComponent]
public sealed class MarinaWeather : MonoBehaviour {
    const string Preference="Apex.Marina.Rain";
    static readonly int RainId=Shader.PropertyToID("_MarinaRainAmount");
    static readonly int EconomyId=Shader.PropertyToID("_MarinaEconomyRain");
    static MarinaWeather active;
    public static bool IsRaining { get; private set; }
    public enum Mode { Clear, RainEconomy, RainDetailed }
    public static Mode Selected {
        get=>(Mode)Mathf.Clamp(PlayerPrefs.GetInt(Preference,0),0,(int)Mode.RainDetailed);
        set {
            PlayerPrefs.SetInt(Preference,(int)value);
            PlayerPrefs.Save();
            if(active)active.Apply(value!=Mode.Clear);
        }
    }
    public static bool RainSelected {
        get=>Selected!=Mode.Clear;
        set {
            if(!value)Selected=Mode.Clear;
            else if(Selected==Mode.Clear)Selected=Mode.RainEconomy;
        }
    }

    struct Searchlight {
        public Transform beam;
        public Vector3 lens;
        public Quaternion rest;
        public float halfLength;
    }
    readonly List<Searchlight> showLights=new(6);
    MarinaRainEffects showers;
    AudioSource ambience;

    void OnEnable(){
        active=this;
        Apply(RainSelected);
    }

    void Start(){
        const string group="Marine air and festival searchlights";
        Transform rig=null;
        foreach(Transform district in transform){
            rig=district.Find(group);
            if(rig)break;
        }
        if(!rig)return;
        foreach(Transform beam in rig){
            if(!beam.TryGetComponent<MeshRenderer>(out var renderer))continue;
            var mat=renderer.sharedMaterial;
            if(!mat || !mat.HasProperty("_Length"))continue;
            float half=mat.GetFloat("_Length")*.5f;
            if(half<40)continue; // Only the long-throw projectors sweep across the harbour.
            showLights.Add(new Searchlight{beam=beam,lens=beam.position-beam.up*half,rest=beam.rotation,halfLength=half});
        }
    }

    void Apply(bool raining){
        IsRaining=raining;
        Shader.SetGlobalFloat(RainId,raining?1f:0f);
        Shader.SetGlobalFloat(EconomyId,raining && Selected!=Mode.RainDetailed?1:0);
        if(raining && !showers && !TryGetComponent(out showers))showers=gameObject.AddComponent<MarinaRainEffects>();
        if(showers){
            if(raining)showers.SetQuality(Selected==Mode.RainDetailed);
            showers.SetRain(raining?1:0);
        }
        if(raining && !ambience){
            var clip=Resources.Load<AudioClip>("MarinaRainOnPavement");
            if(clip){
                ambience=gameObject.AddComponent<AudioSource>();ambience.playOnAwake=false;
                ambience.loop=true;ambience.spatialBlend=0;ambience.volume=.31f;ambience.clip=clip;
            }
        }
        if(ambience){
            if(raining && !ambience.isPlaying)ambience.Play();
            else if(!raining)ambience.Stop();
        }
    }

    void Update()=>AimSearchlights(Time.timeSinceLevelLoad);

    void AimSearchlights(float seconds){
        // The shaft geometry is centred halfway along the beam. Sweep around
        // the lens at the quay so the bottom end never slides across the quay.
        for(int i=0;i<showLights.Count;i++){
            var lamp=showLights[i];
            // Cross the sky on two axes perpendicular to the standing beam.
            // Keep sweeping even at the widest point of the fan.
            float phase=seconds*(.57f+.014f*i)+i*1.44f;
            float tilt=10.5f*Mathf.Cos(phase);
            float swing=22f*Mathf.Sin(phase);
            var rotation=lamp.rest*Quaternion.Euler(tilt,0,swing);
            lamp.beam.SetPositionAndRotation(lamp.lens+rotation*Vector3.up*lamp.halfLength,rotation);
        }
    }

    void OnDisable(){
        if(active==this){active=null;IsRaining=false;Shader.SetGlobalFloat(RainId,0);Shader.SetGlobalFloat(EconomyId,0);}
        if(showers)showers.SetRain(0);
        if(ambience)ambience.Stop();
    }
}
}

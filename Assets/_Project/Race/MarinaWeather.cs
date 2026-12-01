using System.Collections.Generic;
using UnityEngine;

namespace Apex {
// Weather is a local visual preference, so time trials and network wheel physics
// use the same surface settings in both conditions.
[DisallowMultipleComponent]
public sealed class MarinaWeather : MonoBehaviour {
    const string Preference="Apex.Marina.Rain";
    static readonly int RainId=Shader.PropertyToID("_MarinaRainAmount");
    static MarinaWeather active;
    public static bool IsRaining { get; private set; }
    public static bool RainSelected {
        get=>PlayerPrefs.GetInt(Preference,0)==1;
        set {
            PlayerPrefs.SetInt(Preference,value?1:0);
            PlayerPrefs.Save();
            if(active)active.Apply(value);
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
            if(half<40)continue; // Fixed street lamps also use this optical material.
            showLights.Add(new Searchlight{beam=beam,lens=beam.position-beam.up*half,rest=beam.rotation,halfLength=half});
        }
    }

    void Apply(bool raining){
        IsRaining=raining;
        Shader.SetGlobalFloat(RainId,raining?1f:0f);
        if(raining && !showers && !TryGetComponent(out showers))showers=gameObject.AddComponent<MarinaRainEffects>();
        if(showers)showers.SetRain(raining?1:0);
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

    void Update(){
        // The shaft geometry is centred halfway along the beam. Sweep around
        // the lens at the quay so the bottom end never slides across the quay.
        float t=Time.timeSinceLevelLoad;
        for(int i=0;i<showLights.Count;i++){
            var lamp=showLights[i];
            float yaw=17*Mathf.Sin(t*(.135f+.009f*i)+i*1.57f);
            float pitch=4.5f*Mathf.Sin(t*.22f+i*2.3f);
            var rotation=Quaternion.AngleAxis(yaw,Vector3.up)*lamp.rest*Quaternion.Euler(pitch,0,0);
            lamp.beam.SetPositionAndRotation(lamp.lens+rotation*Vector3.up*lamp.halfLength,rotation);
        }
    }

    void OnDisable(){
        if(active==this){active=null;IsRaining=false;Shader.SetGlobalFloat(RainId,0);}
        if(showers)showers.SetRain(0);
        if(ambience)ambience.Stop();
    }
}
}

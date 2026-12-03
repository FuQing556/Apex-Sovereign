using UnityEngine;

namespace Apex {
    public sealed class RidgeAmbience : MonoBehaviour {
        // Branches in three actual baked crowns at the north hairpin, east creek and southern saddle.
        static readonly Vector3[] Roosts={new(99.4f,.8f,236.2f),new(309.8f,4.2f,-5.3f),new(50.4f,9.5f,-280.2f)};
        readonly AudioSource[] birds=new AudioSource[Roosts.Length];
        readonly float[] nextCall=new float[Roosts.Length];
        readonly System.Random phrasing=new(317);
        AudioSource air;
        AudioClip[] calls;
        Transform listener;
        float quietUntil;

        public void Bind(Transform camera,DrivingSounds sounds){
            listener=camera;
            air=gameObject.AddComponent<AudioSource>();
            air.clip=sounds.ridgeAir;air.loop=true;air.playOnAwake=false;
            air.volume=.14f;air.priority=200;
            if(air.clip)air.Play();
            calls=sounds.ridgeBirds;
            for(int i=0;i<birds.Length;i++){
                var perch=new GameObject("Forest-edge call "+(i+1));
                perch.transform.SetParent(transform,false);perch.transform.localPosition=Roosts[i];
                var bird=perch.AddComponent<AudioSource>();
                bird.playOnAwake=false;bird.spatialBlend=1;bird.dopplerLevel=0;
                bird.rolloffMode=AudioRolloffMode.Linear;bird.minDistance=9;bird.maxDistance=112;
                bird.volume=.25f;bird.priority=180;birds[i]=bird;
                nextCall[i]=Time.time+2+i;
            }
        }
        void Update(){
            if(!listener || !air)return;
            float exposure=Mathf.InverseLerp(5,40,listener.position.y-transform.position.y);
            air.volume=Mathf.Lerp(air.volume,Mathf.Lerp(.12f,.24f,exposure),1-Mathf.Exp(-Time.deltaTime));
            float now=Time.time;
            if(now<quietUntil || calls==null || calls.Length==0)return;
            for(int i=0;i<birds.Length;i++){
                var bird=birds[i];
                if(now<nextCall[i] || (bird.transform.position-listener.position).sqrMagnitude>95*95)continue;
                bird.clip=calls[phrasing.Next(calls.Length)];
                bird.pitch=.92f+.14f*(float)phrasing.NextDouble();
                if(bird.clip)bird.Play();
                nextCall[i]=now+phrasing.Next(11,23);
                quietUntil=now+4f;break;
            }
        }
    }
}

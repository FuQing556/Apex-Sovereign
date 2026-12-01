using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Apex {
    [DefaultExecutionOrder(50), RequireComponent(typeof(RaceCar))]
    public sealed class TyreSlipPlume : MonoBehaviour {
        public Material plume;
        [Min(0)] public float onsetMetresPerSecond = 2.4f;
        [Min(.1f)] public float fullPlumeMetresPerSecond = 14;
        [Min(0)] public float particlesPerSecond = 42;
        public Color rubberColour = new Color(.83f,.85f,.87f,.46f);
        public Color dustColour = new Color(.71f,.62f,.46f,.48f);

        RaceCar car;
        ParticleSystem smoke;
        const float MaxLifetime=1.8f;
        // Limit both particle density along the road and the total work for a stationary burnout.
        const float MaxRateMultiplier=2.4f;
        const float DenseSpacing=.36f;
        struct Trail {
            public bool grounded;
            public RoadCover cover;
            public Vector3 origin;
            public float amount, carry, recentScrubMetres;
            public uint sequence;
        }
        Trail[] trails;
        int resetGeneration;
        bool wet;

        void Start() {
            car=GetComponent<RaceCar>();
            if(!plume){enabled=false;return;}
            trails=new Trail[car.wheels.Length];
            resetGeneration=car.ResetGeneration;
            var emitter=new GameObject("轮胎烟尘");
            emitter.transform.SetParent(transform,false);
            smoke=emitter.AddComponent<ParticleSystem>();
            smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=smoke.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.playOnAwake=false;
            main.maxParticles=Mathf.Max(1,car.wheels.Length*Mathf.CeilToInt(MaxRateMultiplier*particlesPerSecond*MaxLifetime));
            main.startLifetime=1.4f;
            var emission=smoke.emission; emission.enabled=false;
            var shape=smoke.shape; shape.enabled=false;
            var size=smoke.sizeOverLifetime; size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(
                new Keyframe(0,.54f),new Keyframe(.34f,1.18f),new Keyframe(1,2.24f)));
            var fade=smoke.colorOverLifetime;fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.10f,0),new GradientAlphaKey(.96f,.12f),new GradientAlphaKey(.53f,.52f),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            var renderer=smoke.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=plume;renderer.sortMode=ParticleSystemSortMode.Distance;
            // Place the visible cloud above its contact while keeping its world-space
            // particle origin on the tyre trace on banked roads and on replica cars.
            renderer.pivot=new Vector3(0,.15f,0);
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>{
                ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.AgePercent,ParticleSystemVertexStream.StableRandomX});
            var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var properties=new MaterialPropertyBlock();
            properties.SetFloat("_SoftIntersection",pipeline && pipeline.supportsCameraDepthTexture?1:0);
            renderer.SetPropertyBlock(properties);
            smoke.Play();
        }

        void LateUpdate()=>EmitContacts(Time.deltaTime);

        void EmitContacts(float dt) {
            if(!smoke || dt<=0)return;
            // The coast's two wet modes replace the dry contact effects for all
            // cars, including replicas. Saturated turf cannot loft dry dust.
            bool raining=MarinaWeather.IsRaining;
            if(wet!=raining){
                wet=raining;
                smoke.Clear(false);
                if(trails!=null)System.Array.Clear(trails,0,trails.Length);
            }
            if(wet)return;
            // Unity retains the native emitter during a Play-mode script reload,
            // but drops the managed per-wheel interpolation history.
            if(trails==null || trails.Length!=car.wheels.Length){
                trails=new Trail[car.wheels.Length];
                smoke.Clear();
            }
            bool discontinuity=resetGeneration!=car.ResetGeneration || dt>.16f;
            resetGeneration=car.ResetGeneration;
            // Dropped frames, off-track resets and snapshot jumps must not draw a trail across the map.
            dt=Mathf.Min(dt,.10f);
            Vector3 velocity=car.VisualVelocity;
            float speed=velocity.magnitude;
            for(int i=0;i<car.wheels.Length;i++){
                ref Trail trail=ref trails[i];
                if(!car.TyreContact(i,out var contact,out var point,out var normal,out _)){trail=default;continue;}
                var origin=point+normal*.06f;
                float travelled=Vector3.Distance(trail.origin,origin);
                bool grass=contact.cover==RoadCover.Grass;
                if(discontinuity || !trail.grounded || trail.cover!=contact.cover || travelled>1f+speed*dt*1.8f){
                    trail=new Trail{grounded=true,cover=contact.cover,origin=origin,sequence=(uint)(53*i)};
                    travelled=0;
                }
                var alongGround=Vector3.ProjectOnPlane(velocity,normal);
                float groundSpeed=alongGround.magnitude;
                float target=Mathf.InverseLerp(onsetMetresPerSecond,fullPlumeMetresPerSecond,contact.slip);
                if(grass){
                    target=Mathf.Max(target,.45f*Mathf.InverseLerp(3,22,groundSpeed));
                }else{
                    // A brief spin as the clutch bites scuffs the tread before it
                    // produces a visible cloud. A sustained stationary burnout still smokes.
                    const float memorySeconds=.40f;
                    float excess=Mathf.Max(0,contact.slip-onsetMetresPerSecond);
                    float blend=1-Mathf.Exp(-dt/memorySeconds);
                    trail.recentScrubMetres=Mathf.Lerp(trail.recentScrubMetres,excess*memorySeconds,blend);
                    float sustained=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,2.5f,trail.recentScrubMetres));
                    float rolling=Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,21,groundSpeed));
                    target*=Mathf.Lerp(sustained,1,rolling);
                }
                float responseTime=target>trail.amount?.045f:.095f;
                trail.amount=Mathf.Lerp(trail.amount,target,1-Mathf.Exp(-dt/responseTime));
                if(trail.amount<.008f && target<=0){trail.carry=0;trail.origin=origin;continue;}
                float timeBudget=particlesPerSecond*trail.amount*dt;
                float spaceBudget=travelled*Mathf.Sqrt(trail.amount)/DenseSpacing;
                float budget=Mathf.Min(Mathf.Max(timeBudget,spaceBudget),particlesPerSecond*MaxRateMultiplier*dt);
                int count=Mathf.FloorToInt(trail.carry+budget);
                Color colour=grass?dustColour:rubberColour;
                // Reduce the parcel itself for weak low-speed scuffs as well as its emission rate.
                float wisp=grass?0:1-Mathf.Max(Mathf.InverseLerp(10,21,groundSpeed),Mathf.InverseLerp(.12f,.72f,trail.amount));
                colour.a*=Mathf.Lerp(1,.42f,wisp);
                // More, softer billboards preserve density when the car covers a long distance per frame.
                colour.a*=Mathf.Lerp(.27f,1f,budget>0?timeBudget/budget:0);
                var outward=car.transform.right*(i%2==0?-1:1);
                var across=Vector3.ProjectOnPlane(outward,normal).normalized;
                for(int j=0;j<count;j++){
                    float fraction=(j+1-trail.carry)/budget;
                    float age=(1-fraction)*dt;
                    trail.sequence++;
                    float variation=(trail.sequence*73u%101u)/100f;
                    float curl=(trail.sequence*47u%89u)/88f;
                    // Each parcel starts in the wheel wake. Road dust spreads low, while hot
                    // rubber smoke rises and folds across the wake as the tyres move on.
                    float lift=grass?.28f+.49f*curl:.44f+(.64f+.61f*curl)*trail.amount;
                    float splay=(grass?.62f:1.05f)*Mathf.Lerp(.2f,1.55f,curl)*Mathf.Clamp01(speed/11f);
                    var drift=alongGround*(.045f+.065f*variation)+normal*lift+across*splay;
                    float startSize=(grass?1.02f:1.06f)+trail.amount*(grass?.58f:1.12f);
                    startSize*=Mathf.Lerp(1,.47f,wisp);
                    var p=new ParticleSystem.EmitParams {
                        position=Vector3.Lerp(trail.origin,origin,fraction)+drift*age,
                        velocity=drift,startSize=startSize*Mathf.Lerp(.84f,1.16f,variation),
                        startLifetime=Mathf.Lerp(grass?.74f:.92f,grass?1.31f:MaxLifetime,trail.amount)*Mathf.Lerp(.90f,1f,curl)*Mathf.Lerp(1,.55f,wisp)-age,
                        startColor=colour
                    };
                    smoke.Emit(p,1);
                }
                trail.carry+=budget-count;
                trail.origin=origin;
            }
        }
    }
}

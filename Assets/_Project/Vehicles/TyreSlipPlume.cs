using UnityEngine;

namespace Apex {
    [DefaultExecutionOrder(50), RequireComponent(typeof(RaceCar))]
    public sealed class TyreSlipPlume : MonoBehaviour {
        public Material plume;
        [Min(0)] public float onsetMetresPerSecond = 2.4f;
        [Min(.1f)] public float fullPlumeMetresPerSecond = 14;
        [Min(0)] public float particlesPerSecond = 42;
        public Color rubberColour = new Color(.83f,.85f,.87f,.46f);
        public Color dustColour = new Color(.54f,.46f,.29f,.32f);

        RaceCar car;
        ParticleSystem smoke;
        const float MaxLifetime=1.55f;
        // Limit both particle density along the road and the total work for a stationary burnout.
        const float MaxRateMultiplier=2.4f;
        const float DenseSpacing=.36f;
        struct Trail {
            public bool grounded;
            public RoadCover cover;
            public Vector3 origin;
            public float amount, carry;
            public uint sequence;
        }
        Trail[] trails;
        int resetGeneration;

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
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.24f,1,1.8f));
            var fade=smoke.colorOverLifetime;fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.3f,0),new GradientAlphaKey(1,.11f),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            var renderer=smoke.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=plume;renderer.sortMode=ParticleSystemSortMode.Distance;
            smoke.Play();
        }

        void LateUpdate()=>EmitContacts(Time.deltaTime);

        void EmitContacts(float dt) {
            if(!smoke || dt<=0)return;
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
                float target=Mathf.InverseLerp(onsetMetresPerSecond,fullPlumeMetresPerSecond,contact.slip);
                if(grass)target=Mathf.Max(target,.45f*Mathf.InverseLerp(3,22,speed));
                if(discontinuity || !trail.grounded || trail.cover!=contact.cover || travelled>1f+speed*dt*1.8f){
                    trail=new Trail{grounded=true,cover=contact.cover,origin=origin,sequence=(uint)(53*i)};
                    travelled=0;
                }
                float responseTime=target>trail.amount?.045f:.095f;
                trail.amount=Mathf.Lerp(trail.amount,target,1-Mathf.Exp(-dt/responseTime));
                if(trail.amount<.008f && target<=0){trail.carry=0;trail.origin=origin;continue;}
                float timeBudget=particlesPerSecond*trail.amount*dt;
                float spaceBudget=travelled*Mathf.Sqrt(trail.amount)/DenseSpacing;
                float budget=Mathf.Min(Mathf.Max(timeBudget,spaceBudget),particlesPerSecond*MaxRateMultiplier*dt);
                int count=Mathf.FloorToInt(trail.carry+budget);
                Color colour=grass?dustColour:rubberColour;
                // More, softer billboards preserve density when the car covers a long distance per frame.
                colour.a*=Mathf.Lerp(.27f,1f,budget>0?timeBudget/budget:0);
                var drift=velocity*.10f+normal*(.6f+.65f*trail.amount);
                for(int j=0;j<count;j++){
                    float fraction=(j+1-trail.carry)/budget;
                    float age=(1-fraction)*dt;
                    trail.sequence++;
                    float variation=(trail.sequence*73u%101u)/100f;
                    var p=new ParticleSystem.EmitParams {
                        position=Vector3.Lerp(trail.origin,origin,fraction)+drift*age,
                        velocity=drift,startSize=(.62f+.75f*trail.amount)*Mathf.Lerp(.87f,1.13f,variation),
                        startLifetime=Mathf.Lerp(.8f,MaxLifetime,trail.amount)-age,
                        rotation=trail.sequence*137u%360u,startColor=colour
                    };
                    smoke.Emit(p,1);
                }
                trail.carry+=budget-count;
                trail.origin=origin;
            }
        }
    }
}

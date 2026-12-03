using UnityEngine;

namespace Apex {
    [DefaultExecutionOrder(40), DisallowMultipleComponent]
    public sealed class VehicleAudio : MonoBehaviour {
        RaceCar car;
        DrivingSounds bank;
        AudioSource low, high, redline, asphalt, kerb, grass, scrub, actions;
        float rpm, nextImpact;
        int lastGear;
        bool lastReverse, wasBoosting;
        int lastReset;
        float airtime, pavedTime;
        bool heardContact, started;
        Vector3 airborneVelocity;
        AudioSource scrape;
        float rubSpeed, rubUntil;

        // Attach only to participants in the session. Showroom models and offline solvers are silent.
        public static void Attach(RaceCar car, DrivingSounds bank){
            if(!bank)return;
            var audio=car.gameObject.AddComponent<VehicleAudio>();
            audio.car=car;
            audio.bank=bank;
            audio.rpm=car.spec.idle;
            audio.lastGear=car.Gear;
            audio.lastReverse=car.Reversing;
            audio.low=audio.Source(bank.engineLow);
            audio.high=audio.Source(bank.engineHigh);
            if(bank.engineRedline)audio.redline=audio.Source(bank.engineRedline);
            audio.asphalt=audio.Source(bank.asphalt);
            audio.kerb=audio.Source(bank.kerb);
            audio.grass=audio.Source(bank.grass);
            audio.scrub=audio.Source(bank.tyreScrub);
            audio.actions=audio.Source(null);
        }
        AudioSource Source(AudioClip loop){
            var source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.spatialBlend=1;
            source.dopplerLevel=0;
            source.minDistance=bank.fullVolumeDistance;
            if(loop){
                source.loop=true;
                source.clip=loop;
                source.volume=0;
                source.Play();
            }
            return source;
        }

        void FixedUpdate(){
            if(car.Replica && !car.HasNetworkPose)return;
            bool continuous=started && lastReset==car.ResetGeneration;
            started=true;lastReset=car.ResetGeneration;
            if(!continuous){airtime=pavedTime=0;heardContact=false;}
            float blend=1-Mathf.Exp(-Time.fixedDeltaTime/bank.responseSeconds);
            rpm=Mathf.Lerp(rpm,car.EngineRpm,blend);
            float band=Mathf.SmoothStep(0,1,Mathf.InverseLerp(bank.crossfadeRpm.x,bank.crossfadeRpm.y,rpm));
            float top=redline?Mathf.SmoothStep(0,1,Mathf.InverseLerp(bank.redlineCrossfadeRpm.x,bank.redlineCrossfadeRpm.y,rpm)):0;
            float load=car.AppliedCommand.throttle;
            if(car.Replica)load=car.BrakeLampsOn?0:Mathf.InverseLerp(car.spec.idle,bank.highRpm,rpm)*.7f;
            else if(car.spec.competition)load=car.Driveline.FiringThrottle;
            float gain=Mathf.Lerp(bank.idleGain,bank.powerGain,load);
            Mix(low,gain*Mathf.Sqrt(1-band),rpm/bank.lowRpm,blend);
            Mix(high,gain*Mathf.Sqrt(band*(1-top)),rpm/bank.highRpm,blend);
            if(redline)Mix(redline,gain*Mathf.Sqrt(band*top),rpm/bank.redlineRpm,blend);

            float paved=0, ridges=0, verge=0, sliding=0;
            int contacts=0;bool onVerge=false;
            Vector3 contactNormal=Vector3.zero;
            for(int i=0;i<car.wheels.Length;i++){
                float slip,rollSpeed;Vector3 normal;
                if(car.Replica){
                    var sample=car.WheelSamples[i];
                    if(sample.load<=0)continue;
                    normal=car.transform.TransformDirection(sample.normal);
                    slip=sample.slip;rollSpeed=Vector3.ProjectOnPlane(car.VisualVelocity,normal).magnitude;
                }else{
                    var wheel=car.wheels[i];
                    if(!wheel.GetGroundHit(out var hit))continue;
                    var velocity=car.Chassis.GetPointVelocity(hit.point);
                    normal=hit.normal;slip=RaceCar.TyreScrubSpeed(wheel,hit,velocity);
                    rollSpeed=Vector3.ProjectOnPlane(velocity,normal).magnitude;
                }
                contacts++;contactNormal+=normal;
                var cover=car.WheelCover(i);
                float slide=bank.ScrubFraction(cover,slip);
                float roll=Mathf.Clamp01(rollSpeed/bank.roadReferenceSpeed);
                switch(cover){
                    case RoadCover.Grass: onVerge=true;verge+=Mathf.Max(roll,Mathf.InverseLerp(bank.audibleSlip.x,bank.audibleSlip.y,slip));break;
                    case RoadCover.Kerb: ridges+=roll;sliding+=slide*slide;break;
                    default: paved+=roll;sliding+=slide*slide;break;
                }
            }
            float n=car.wheels.Length;
            float pace=Mathf.Clamp(car.Speed/bank.roadReferenceSpeed,.35f,2.5f);
            Mix(asphalt,bank.asphaltGain*Mathf.Sqrt(paved/n),.70f+.3f*pace,blend);
            Mix(kerb,bank.kerbGain*Mathf.Sqrt(ridges/n),pace,blend);
            Mix(grass,bank.grassGain*Mathf.Sqrt(verge/n),.65f+.35f*pace,blend);
            float squeal=Mathf.Sqrt(sliding/n);
            Mix(scrub,bank.scrubGain*squeal,.82f+.32f*squeal,blend);

            if(contacts==0){
                if(heardContact)airtime+=Time.fixedDeltaTime;
                airborneVelocity=car.VisualVelocity;
                pavedTime=0;
            }else{
                if(airtime>=.15f && car.Speed>3){
                    float compression=-Vector3.Dot(airborneVelocity,contactNormal.normalized);
                    float strength=Mathf.InverseLerp(1.1f,6f,compression);
                    if(strength>0)Play(bank.landing,.62f*Mathf.Sqrt(strength));
                }
                if(onVerge && pavedTime>.45f && car.Speed>7)
                    Play(bank.vergeStrike,.22f+.24f*Mathf.InverseLerp(7,38,car.Speed));
                airtime=0;heardContact=true;
                pavedTime=onVerge?0:pavedTime+Time.fixedDeltaTime;
            }
            if(continuous && (car.EnabledDrive || car.Replica) && (car.Gear!=lastGear || car.Reversing!=lastReverse))
                Play(bank.shift,bank.shiftGain);
            bool boosting=car.BoostRemaining>0;
            if(boosting && !wasBoosting)Play(bank.boost,bank.boostGain);
            lastGear=car.Gear;lastReverse=car.Reversing;wasBoosting=boosting;
            if(scrape && scrape.isPlaying){
                float rubbing=continuous && Time.fixedTime<rubUntil?rubSpeed:0;
                Mix(scrape,.42f*Mathf.InverseLerp(2,26,rubbing),.76f+.48f*Mathf.InverseLerp(2,38,rubbing),blend);
                if(rubbing==0 && scrape.volume<.002f)scrape.Stop();
            }
        }

        static void Mix(AudioSource source,float volume,float pitch,float blend){
            source.volume=Mathf.Lerp(source.volume,volume,blend);
            source.pitch=Mathf.Clamp(pitch,.1f,3);
        }
        void Play(AudioClip clip,float gain){
            if(clip)actions.PlayOneShot(clip,gain);
        }
        void OnCollisionEnter(Collision hit){
            SoundImpact(hit);
        }
        void OnCollisionStay(Collision hit){
            if(hit.rigidbody && hit.rigidbody.TryGetComponent<RaceCar>(out _))SoundImpact(hit);
            if(!bank || !bank.barrierScrape || hit.rigidbody || car.Replica || car.Speed<2)return;
            for(int i=0;i<hit.contactCount;i++){
                var contact=hit.GetContact(i);
                if(Mathf.Abs(contact.normal.y)>.45f)continue;
                float speed=Vector3.ProjectOnPlane(car.Chassis.GetPointVelocity(contact.point),contact.normal).magnitude;
                if(speed<2)continue;
                rubSpeed=speed;rubUntil=Time.fixedTime+.09f;
                if(!scrape)scrape=Source(bank.barrierScrape);
                if(!scrape.isPlaying)scrape.Play();
                break;
            }
        }
        void SoundImpact(Collision hit){
            if(!bank || Time.fixedTime<nextImpact)return;
            // A pair of car bodies emits a single spatial impact sound.
            if(hit.rigidbody && hit.rigidbody.TryGetComponent<RaceCar>(out var other) &&
               car.GetEntityId().CompareTo(other.GetEntityId())>0 && other.TryGetComponent<VehicleAudio>(out _))return;
            float deltaSpeed=hit.impulse.magnitude/car.Chassis.mass;
            float strength=Mathf.InverseLerp(bank.impactDeltaSpeed.x,bank.impactDeltaSpeed.y,deltaSpeed);
            if(strength<=0)return;
            Play(bank.impact,bank.impactGain*Mathf.Sqrt(strength));
            nextImpact=Time.fixedTime+bank.impactCooldown;
        }
    }
}

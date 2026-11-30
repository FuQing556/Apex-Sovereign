using UnityEngine;

namespace Apex {
// Crank inertia and a capacity-limited friction clutch. WheelCollider owns wheel inertia
// and tyre reactions; this solver applies the same clutch impulse to each side via the gears.
public sealed class CompetitionDriveline {
    const float RpmToRad = 2 * Mathf.PI / 60;
    float omega, shiftTime, previousWheelSpeed, previousAxleTorque, reaction;
    bool sampled, matchingUpshift;
    float upshiftRecoveryRemaining, shiftAxleTorque;
    public float EngineRpm => omega / RpmToRad;
    public float ShaftRpm { get; private set; }
    public float ClutchNm { get; private set; }
    public float Engagement { get; private set; }
    public float Charge { get; private set; }
    public bool FuelCut { get; private set; }
    public float FiringThrottle { get; private set; }

    public void Reset(float idle) {
        omega = idle * RpmToRad;
        ShaftRpm = ClutchNm = Engagement = Charge = shiftTime = upshiftRecoveryRemaining = FiringThrottle = 0;
        sampled = FuelCut = matchingUpshift = false;
        previousWheelSpeed = previousAxleTorque = reaction = 0;
    }

    public float Step(CarSpec spec, float dt, float pedal, float clutchPedal, float wheelRpm,
        float ratio, float wheelInertia, float reactionLimit, bool shifted, bool enabled, bool upshift=false) {
        var setup = spec.competition;
        if (shifted) {
            shiftTime = setup.shiftOpenSeconds;
            upshiftRecoveryRemaining = upshift ? setup.clutchEngagementSeconds : 0;
            matchingUpshift = upshift;
            // Take up the new gear with a reserve below peak tyre force. If the
            // axle was already transmitting more, preserve that pre-shift demand.
            shiftAxleTorque = Mathf.Max(Mathf.Max(0,previousAxleTorque),.6f*reactionLimit);
            Engagement = 0;
        }
        ShaftRpm = wheelRpm * ratio;
        Charge = Mathf.MoveTowards(Charge, pedal, dt / (pedal > Charge ? setup.boostFillSeconds : setup.boostReleaseSeconds));
        float rpm = EngineRpm;
        float syncBand = Mathf.Max(80, .035f * Mathf.Abs(ShaftRpm));
        float excessRpm = rpm - ShaftRpm;
        if(matchingUpshift && shiftTime<=0 && (clutchPedal>.1f || !enabled || reactionLimit<=0 ||
            excessRpm<=syncBand))matchingUpshift=false;
        if(rpm>=setup.limiterRpm) FuelCut=true;
        if(rpm<=setup.limiterResumeRpm) FuelCut=false;
        float mapRpm = Mathf.Max(spec.idle,rpm);
        float fullTorque = spec.enginePowerMap ? spec.enginePowerMap.TorqueNm(mapRpm) : spec.engineNm.Evaluate(mapRpm);
        float boostedTorque = fullTorque * Mathf.Lerp(setup.minimumBoostTorqueFraction,1,Charge);
        // The driver's pedal stays down through a flat upshift. Interrupt combustion
        // while unloaded, then restore torque progressively as the clutch takes up.
        float shiftTorque = 1;
        if (upshiftRecoveryRemaining > 0) {
            // Overlap combustion recovery with the final part of clutch take-up.
            // A large positive rev mismatch still needs a full cut to slow the crank.
            if (shiftTime <= 0) {
                float allowed = 1;
                if (matchingUpshift) {
                    allowed = 1 - Mathf.InverseLerp(syncBand, 4 * syncBand, excessRpm);
                    // Leave net clutch drag to bring the crank down even at full pedal in a low gear.
                    float demandNm = pedal * boostedTorque;
                    if (demandNm > 0)
                        allowed = Mathf.Min(allowed, Mathf.Min(.5f, .35f * Mathf.Max(0,ClutchNm) / demandNm));
                }
                float remaining = Mathf.Max(upshiftRecoveryRemaining - dt, (1 - allowed) * setup.clutchEngagementSeconds);
                upshiftRecoveryRemaining = Mathf.Clamp(remaining, 0, upshiftRecoveryRemaining);
            }
            shiftTorque = Mathf.SmoothStep(0, 1, 1-upshiftRecoveryRemaining/setup.clutchEngagementSeconds);
        }
        FiringThrottle = FuelCut ? 0 : pedal * shiftTorque;
        float gasTorque = boostedTorque * FiringThrottle;
        float drag = setup.overrunNm * Mathf.InverseLerp(spec.idle,spec.upshift,rpm) * (1-FiringThrottle);
        float inertia = setup.engineInertia;
        float freeOmega = Mathf.Max(0, omega + (gasTorque-drag) * dt / inertia);
        // Automatic anti-stall opens at walking speed; a held pedal always opens the clutch.
        float launch = Mathf.InverseLerp(spec.idle,setup.launchRpm,Mathf.Max(rpm,ShaftRpm));
        float target = enabled && shiftTime <= 0 ? launch * (1-Mathf.Clamp01(clutchPedal)) : 0;
        Engagement = Mathf.Min(1-Mathf.Clamp01(clutchPedal), Mathf.MoveTowards(Engagement,target,dt/setup.clutchEngagementSeconds));
        if (!enabled) Engagement = 0;
        // Treat a sub-microsecond residual as zero at the physics tick boundary.
        shiftTime = shiftTime <= dt + .000001f ? 0 : shiftTime - dt;
        // Equivalent angular impulse required to synchronize both inertias this step.
        // The previous wheel step also contained tyre, brake and damping reactions.
        // Treating grounded wheels as free flywheels here makes the clutch slip indefinitely.
        float wheelSpeed=wheelRpm*RpmToRad;
        if(sampled){
            float measured=previousAxleTorque-wheelInertia*(wheelSpeed-previousWheelSpeed)/dt;
            float blend=1-Mathf.Exp(-dt/setup.axleLoadResponseSeconds);
            reaction=Mathf.Lerp(reaction,Mathf.Clamp(measured,-reactionLimit,reactionLimit),blend);
        }
        reaction=Mathf.Clamp(reaction,-reactionLimit,reactionLimit);
        previousWheelSpeed=wheelSpeed;
        sampled=true;
        float freeShaft=(wheelSpeed-reaction*dt/wheelInertia)*ratio;
        float efficiency=freeOmega>=freeShaft?spec.efficiency:1/spec.efficiency;
        float inverseInertia = 1/inertia + ratio*ratio*efficiency / wheelInertia;
        float syncTorque = (freeOmega-freeShaft)/(dt*inverseInertia);
        float capacity = setup.clutchCapacityNm * Engagement;
        if(matchingUpshift && syncTorque>0) {
            float takeupTorque = shiftAxleTorque / Mathf.Max(.001f,Mathf.Abs(ratio)*efficiency);
            capacity = Mathf.Min(capacity,Mathf.Max(setup.overrunNm,takeupTorque));
        }
        ClutchNm = Mathf.Clamp(syncTorque,-capacity,capacity);
        omega = Mathf.Max(0,freeOmega - ClutchNm*dt/inertia);
        // Idle governor only recovers speed with the clutch released/slipping at launch.
        if (omega < spec.idle*RpmToRad && Engagement < 1) {
            float idleTorque=spec.enginePowerMap?spec.enginePowerMap.TorqueNm(spec.idle):spec.engineNm.Evaluate(spec.idle);
            omega = Mathf.MoveTowards(omega,spec.idle*RpmToRad,idleTorque*dt/inertia);
        }
        previousAxleTorque=ClutchNm * ratio * efficiency;
        return previousAxleTorque;
    }
}
}

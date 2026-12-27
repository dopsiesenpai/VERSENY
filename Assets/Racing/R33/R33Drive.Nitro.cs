using UnityEngine;
using static UnityEngine.Mathf;

public partial class R33Drive
{
    internal float physicalBoost;
    internal float NitroTier { get; private set; }
    int ignitionTier;
    enum NitroPhase { Idle, Windup, Hold, Running }
    NitroPhase nitroPhase;
    float windupTime;
    internal float Windup { get; private set; }
    internal bool ImpactFrame => nitroPhase == NitroPhase.Hold;
    internal float FinalHit { get; private set; }
    internal uint NitroBurst { get; private set; }
    internal bool EndBurst { get; private set; }

    void PrimeNitro()
    {
        ignitionTier = charge >= .9f ? 1 : 0;
        boostPunch = boostTail = Windup = FinalHit = windupTime = 0;
        nitroPhase = NitroPhase.Windup;
    }

    void FinishNitro()
    {
        boostTail = physicalBoost;
        bool fired = nitroPhase == NitroPhase.Running;
        nitroPhase = NitroPhase.Idle;
        Windup = boostPunch = 0;
        FinalHit = fired ? physicalBoost : 0;
        if (FinalHit < .1f) return;
        EndBurst = true;
        NitroBurst++;
        Accent(clunk, .42f * FinalHit, .68f);
        Accent(landing, .17f * FinalHit, .86f);
    }

    void ResetNitro()
    {
        nitroPhase = NitroPhase.Idle;
        Windup = FinalHit = 0;
    }

    // Presentation only. Never stall vehicle simulation, network ticks or the race clock.
    void AdvanceNitro(float dt)
    {
        FinalHit *= Exp(-13 * dt);
        if (dt <= 0 || nitroPhase == NitroPhase.Idle || nitroPhase == NitroPhase.Running) return;
        if (!Delivering)
        {
            Windup = windupTime = 0;
            nitroPhase = NitroPhase.Windup;
            return;
        }
        if (nitroPhase == NitroPhase.Windup)
        {
            windupTime += dt;
            Windup = SmoothStep(0, 1, windupTime / .095f);
            if (windupTime >= .095f) nitroPhase = NitroPhase.Hold;
            return;
        }
        nitroPhase = NitroPhase.Running;
        Windup = 0;
        boostPunch = 1;
        EndBurst = false;
        NitroBurst++;
        Accent(clunk, .52f, .81f);
        Accent(puff, .9f, 1.06f + .18f * ignitionTier, -.18f);
        Accent(stone, .32f, .84f, .18f);
    }

    // Called once per rendered frame. Tier 0 is normal, 1 is overdrive.
    public void SetBoostState(float intensity, int tier)
    {
        float target = Clamp01(intensity);
        if (target > 0)
        {
            float desired = Clamp(tier, 0, 1);
            NitroTier = physicalBoost == 0 ? desired : MoveTowards(NitroTier, desired, Time.deltaTime * 7);
        }
        physicalBoost = MoveTowards(physicalBoost, target, Time.deltaTime * (target > 0 ? 10 : boosting ? 12 : 3.6f));
    }

    void Start()
    {
        if (ai || menuDisplay || !visualBody) return;
        if (!TryGetComponent<RidgeAirflow>(out _)) gameObject.AddComponent<RidgeAirflow>();
        if (!TryGetComponent<RidgeNitro>(out _)) gameObject.AddComponent<RidgeNitro>();
    }
}

using System;

// Deterministic sprint budget. No input, Unity clock or ability costs.
public sealed class SprintStaminaState
{
    public const float Maximum = 100f;
    public const float DrainPerSecond = 17f, RegenerationPerSecond = 50f;
    public const float RecoveryDelay = .75f, ResumeThreshold = 20f;
    public float Current { get; private set; } = Maximum;
    public float RecoveryRemaining { get; private set; }
    public bool Exhausted { get; private set; }
    public bool Step(bool wantsSprint, float seconds)
    {
        if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (seconds == 0) return false;
        if (wantsSprint && !Exhausted && Current > 0)
        {
            Current = Math.Max(0, Current - DrainPerSecond * seconds);
            Exhausted = Current <= 0;
            RecoveryRemaining = RecoveryDelay;
            return !Exhausted;
        }
        float waited = Math.Min(RecoveryRemaining, seconds);
        RecoveryRemaining -= waited;
        Current = Math.Min(Maximum, Current + RegenerationPerSecond * (seconds - waited));
        if (Exhausted && Current >= ResumeThreshold) Exhausted = false;
        return false;
    }
    public static bool IsValid(float current, float delay, bool exhausted) =>
        !float.IsNaN(current) && !float.IsInfinity(current) && current >= 0 && current <= Maximum &&
        !float.IsNaN(delay) && !float.IsInfinity(delay) && delay >= 0 && delay <= RecoveryDelay &&
        (current > 0 || exhausted) && (!exhausted || current < ResumeThreshold);
    public void Restore(float current, float delay, bool exhausted)
    {
        if (!IsValid(current, delay, exhausted)) throw new ArgumentException("Invalid stamina snapshot.");
        Current = current; RecoveryRemaining = delay; Exhausted = exhausted;
    }
}

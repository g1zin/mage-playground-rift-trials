using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerStamina : MonoBehaviour
{
    private readonly SprintStaminaState state = new SprintStaminaState();
    public float Current => state.Current;
    public float RecoveryRemaining => state.RecoveryRemaining;
    public bool Exhausted => state.Exhausted;
    // Called exactly once by the movement controller; disabled/paused/dead cannot drain or regenerate.
    public bool TrySprint(bool movingAndRequested, float seconds)
    {
        if (!isActiveAndEnabled || PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0 ||
            GetComponent<PlayerCombatHealth>()?.IsDead == true) return false;
        return state.Step(movingAndRequested, seconds);
    }
    internal void RestoreRun(float current, float delay, bool exhausted) => state.Restore(current, delay, exhausted);
}

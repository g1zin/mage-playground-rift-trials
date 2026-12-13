using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class UltimateAbilityController : MonoBehaviour
{
    [SerializeField] private InputActionReference input;
    [SerializeField] private MonoBehaviour effect;
    [SerializeField] private MonoBehaviour resource;
    private MageLoadoutController loadout;
    private float readyAt;
    public InputAction Action => input == null ? null : input.action;
    public bool IsUnlocked { get; private set; }
    public UltimateAbilityData Definition => loadout == null || loadout.Specialization == null || loadout.Specialization.staff == null ? null : loadout.Specialization.staff.ultimate;
    public bool HasImplementation => effect is IUltimateEffect;
    public float CooldownRemaining => Mathf.Max(0, readyAt - Time.time);
    internal void RestoreRunCooldown(float remaining) => readyAt = Time.time + remaining;
    private void Awake()
    {
        loadout = GetComponent<MageLoadoutController>();
        if (effect == null) effect = GetComponent<MageUltimateEffect>() ?? gameObject.AddComponent<MageUltimateEffect>();
    }
    private void OnEnable() { Action?.Enable(); }
    private void OnDisable() { (effect as MageUltimateEffect)?.Cancel(); Action?.Disable(); }
    public bool IsTargeting => (effect as MageUltimateEffect)?.IsTargeting == true;
    public bool HasValidTarget => (effect as MageUltimateEffect)?.HasValidTarget == true;
    public bool IsActive => (effect as MageUltimateEffect)?.IsActive == true;
    private void Update()
    {
        if (IsTargeting && (!Application.isFocused || PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0 ||
            PlayerSlotHotkeys.CancelPressed(gameObject)))
        { (effect as MageUltimateEffect)?.Cancel(); return; }
        if (Application.isFocused && Action != null && Action.WasPressedThisFrame())
        { if (IsActive || IsTargeting) (effect as MageUltimateEffect)?.Cancel(); else TryActivate(); }
        if (Application.isFocused && Action != null && Action.WasReleasedThisFrame() && IsTargeting) ConfirmTarget();
    }
    public bool Unlock(EpicStaffData staff)
    {
        if (IsUnlocked || loadout == null || staff != loadout.Specialization.staff || !loadout.HasEpicStaff || Definition == null || Definition.school != loadout.Specialization.school) return false;
        IsUnlocked = true;
        return true;
    }
    public bool TryActivate() => Activate(false);
    public bool ConfirmTarget()
    {
        bool activated = Activate(true);
        if (!activated) (effect as MageUltimateEffect)?.Cancel();
        return activated;
    }
    private bool Activate(bool confirm)
    {
        if (GetComponent<ThirdPersonPlayerController>()?.IsRolling == true) return false;
        if (GetComponent<PlayerRunSession>() != null && loadout?.HasEquippedEpicStaff != true) return false;
        var health = GetComponent<PlayerCombatHealth>();
        if (confirm && !IsTargeting) return false;
        if (!confirm && IsTargeting) return false;
        if (!isActiveAndEnabled || IsActive || !IsUnlocked || !HasImplementation || Definition == null || PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0 || health == null || health.IsDead || CooldownRemaining > 0) return false;
        var caster = GetComponent<PlayerSpellCaster>();
        var skills = GetComponent<PlayerMageSkills>();
        var shield = GetComponent<PlayerMagicShield>();
        if (caster != null && caster.IsCasting || skills != null && skills.IsBusy || shield != null && (shield.IsCasting || shield.IsRaised)) return false;
        var budget = resource as ISpellResource;
        if (Definition.resourceCost > 0 && (budget == null || !budget.CanSpend(Definition.resourceCost))) return false;
        if (Definition.school == MageSchool.Fire && !confirm)
            return (effect as MageUltimateEffect)?.BeginTargeting() == true;
        if (!((IUltimateEffect)effect).TryActivate(gameObject, Definition))
        { if (confirm) (effect as MageUltimateEffect)?.Cancel(); return false; }
        if (Definition.resourceCost > 0) budget.Spend(Definition.resourceCost);
        readyAt = Time.time + Definition.cooldownSeconds;
        return true;
    }
}

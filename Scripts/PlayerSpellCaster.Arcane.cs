using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class PlayerSpellCaster
{
    [Header("Arcane Bolt (optional; existing scenes retain their loadout)")]
    [SerializeField] private InputActionReference arcaneAction;
    [SerializeField] private ArcaneProjectile arcaneProjectilePrefab;
    [SerializeField] private MonoBehaviour spellResource;
    [SerializeField, Min(0)] private float arcaneResourceCost;
    [SerializeField, Min(0.1f)] private float arcaneCooldown = 1.15f;
    [SerializeField, Min(0.1f)] private float arcaneChargeSeconds = 0.8f;
    // Reserved for a future targeting upgrade; currently all ranks follow the aim.
    [SerializeField] private bool arcaneAutoTargeting;
    private bool pendingArcane, arcaneHeld, arcaneCharged, arcaneRequested;
    private float arcaneStarted, nextArcaneTime, nextBoltTime;
    private int arcaneRemaining, arcaneVolleySize;
    private EnemyHealth arcaneTarget;
    private ArcaneChargeSigil arcaneSigil;
    public InputAction ArcaneAction => PlayerSlotHotkeys.Resolve(gameObject, SkillProgressionDefinition.Arcane, arcaneAction?.action);
    public bool ArcaneUnlocked => progression != null && progression.Rank(SkillProgressionDefinition.Arcane) > 0;
    public bool IsArcaneCasting => pendingCast && pendingArcane;
    public bool IsArcaneCharging => IsArcaneCasting && arcaneHeld;
    public int ArcaneMissileCapacity => Mathf.Clamp(progression != null ? progression.Rank(SkillProgressionDefinition.Arcane) : 1, 1, 3);
    public float ArcaneCooldownRemaining => Mathf.Max(0, nextArcaneTime - Time.time);
    public float ArcaneCooldownDuration => arcaneCooldown * (progression?.Stats(SkillProgressionDefinition.Arcane)?.cooldownMultiplier ?? 1);
    public float ArcaneChargeFraction => IsArcaneCasting && arcaneHeld ? Mathf.Clamp01((Time.time - arcaneStarted) / (arcaneChargeSeconds * (progression?.Stats(SkillProgressionDefinition.Arcane)?.chargeTimeMultiplier ?? 1))) : 0;
    public Vector3 ArcaneOrbOrigin(int index)
    {
        Quaternion yaw = Quaternion.Euler(0, aimCamera.transform.eulerAngles.y, 0);
        // A forward-facing triangle at chest height, clear of the hat and arms.
        Vector3 offset = index == 0 ? new Vector3(0, 0.3f, 1.45f) :
            new Vector3(index == 1 ? -0.42f : 0.42f, 0.7f, 1.45f);
        return transform.position + yaw * offset;
    }
    private bool ArcaneOriginClear(Vector3 origin)
    {
        float radius = arcaneProjectilePrefab.Radius;
        int count = QueryOverlap(origin, radius, Physics.DefaultRaycastLayers);
        for (int i = 0; i < count; i++) if (CombatPhysics.IsSolid(aimOverlaps[i], transform)) return false;
        Vector3 delta = origin - transform.position;
        count = QuerySweep(transform.position, radius, delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers);
        for (int i = 0; i < count; i++) if (CombatPhysics.IsSolid(aimHits[i].collider, transform)) return false;
        return true;
    }
    private void CaptureArcaneInput()
    {
        if (IsArcaneCasting && (!Application.isFocused || PlayerPauseMenu.BlocksGameplay || Cursor.lockState != CursorLockMode.Locked || PlayerSlotHotkeys.CancelPressed(gameObject))) { CancelArcane(); return; }
        if (IsArcaneCasting && arcaneHeld && ArcaneAction != null && !ArcaneAction.IsPressed()) RequestArcaneRelease();
        arcaneRequested = PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Arcane) && ArcaneAction != null && Application.isFocused && Time.deltaTime > 0 && cursorCapturedBeforeUpdate && Cursor.lockState == CursorLockMode.Locked && ArcaneAction.WasPressedThisFrame();
    }
    public bool TryBeginArcaneAttack()
    {
        if (GetComponent<ThirdPersonPlayerController>()?.IsRolling == true) return false;
        var health = GetComponent<PlayerCombatHealth>();
        if (!ArcaneUnlocked || !PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Arcane) || arcaneProjectilePrefab == null || !isActiveAndEnabled || health == null || health.IsDead || PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0 || pendingCast || Time.time < nextArcaneTime || GetComponent<MageUltimateEffect>()?.BlocksPlayerActions == true || GetComponent<PlayerMageSkills>()?.IsBusy == true || GetComponent<PlayerMagicShield>() is PlayerMagicShield shield && (shield.IsCasting || shield.IsRaised)) return false;
        var rank = progression.Stats(SkillProgressionDefinition.Arcane);
        float cost = arcaneResourceCost * rank.resourceCostMultiplier;
        if (cost > 0 && (!(spellResource is ISpellResource resource) || !resource.CanSpend(cost))) return false;
        RefreshAimForSpell(true);
        if (launchBlocked || !ArcaneOriginClear(ArcaneOrbOrigin(0))) { PlayerCombatFeedback.Report(transform, CombatFeedbackKind.Blocked); return false; }
        pendingCast = pendingArcane = arcaneHeld = true;
        PreserveCombatAim();
        arcaneCharged = false; arcaneRemaining = 0; arcaneStarted = Time.time;
        if (arcaneSigil == null)
        {
            var node = new GameObject("Arcane charge sigil"); node.transform.SetParent(transform, false);
            arcaneSigil = node.AddComponent<ArcaneChargeSigil>(); arcaneSigil.Initialize(this);
        }
        arcaneSigil.Begin();
        CastStarted?.Invoke();
        var driver = GetComponent<PlayerLocomotionAnimator>();
        releaseAt = Time.time + Mathf.Max(castWindup, driver == null ? 0.38f : driver.FireHoldDelay);
        return true;
    }
    public bool RequestArcaneRelease()
    {
        if (!IsArcaneCasting || !arcaneHeld) return false;
        float charge = ArcaneChargeFraction;
        if (arcaneSigil != null) arcaneSigil.Refresh(charge);
        arcaneVolleySize = Mathf.Min(ArcaneMissileCapacity, charge >= 1 ? 3 : charge >= .5f ? 2 : 1);
        arcaneCharged = charge >= 1 || arcaneVolleySize > 1;
        arcaneHeld = false;
        arcaneRemaining = arcaneVolleySize;
        arcaneTarget = arcaneAutoTargeting && arcaneCharged ? FindArcaneTarget() : null;
        if (!arcaneCharged) CommitQuickCast(false);
        nextBoltTime = Mathf.Max(Time.time, releaseAt);
        if (arcaneSigil != null) arcaneSigil.Release(charge >= 1);
        return true;
    }
    private EnemyHealth FindArcaneTarget()
    {
        EnemyHealth best = null; float score = 9;
        var view = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        foreach (var candidate in FindObjectsByType<EnemyHealth>())
        {
            if (candidate.IsDead || !candidate.isActiveAndEnabled) continue;
            Vector3 delta = candidate.DamagePoint - view.origin;
            float angle = Vector3.Angle(view.direction, delta);
            if (delta.magnitude <= 30 && angle < score && CombatPhysics.Visible(ArcaneOrbOrigin(0), candidate.DamagePoint, transform, candidate.transform)) { best = candidate; score = angle; }
        }
        return best;
    }
    private void AdvanceArcane()
    {
        if (!IsArcaneCasting) return;
        if (arcaneHeld)
        {
            RefreshArcaneFormation();
            if (ArcaneChargeFraction < 1) return;
            RequestArcaneRelease();
        }
        if (Time.time < nextBoltTime || arcaneRemaining == 0) return;
        int index = arcaneVolleySize == 2 ? 1 + arcaneVolleySize - arcaneRemaining : arcaneVolleySize - arcaneRemaining;
        Vector3 origin = ArcaneOrbOrigin(index);
        if (launchBlocked || !ArcaneOriginClear(origin)) { CancelArcane(); return; }
        var rank = progression.Stats(SkillProgressionDefinition.Arcane);
        if (arcaneRemaining == arcaneVolleySize)
        {
            float cost = arcaneResourceCost * rank.resourceCostMultiplier * (arcaneCharged ? rank.chargedCostMultiplier : 1);
            if (cost > 0 && (!(spellResource is ISpellResource budget) || !budget.CanSpend(cost))) { CancelArcane(); return; }
            if (cost > 0) ((ISpellResource)spellResource).Spend(cost);
            nextArcaneTime = Time.time + ArcaneCooldownDuration;
            FireReleased?.Invoke();
        }
        var bolt = Instantiate(arcaneProjectilePrefab, origin, Quaternion.LookRotation((AimPoint - origin).normalized));
        bolt.Launch(transform, arcaneTarget, rank, AimPoint, index);
        arcaneRemaining--;
        nextBoltTime = Time.time + 0.12f;
        if (arcaneRemaining == 0) pendingCast = pendingArcane = false;
    }
    private void RefreshArcaneFormation()
    {
        if (arcaneSigil != null) arcaneSigil.Refresh(ArcaneChargeFraction);
    }
    private void ClearArcaneFormation() { if (arcaneSigil != null) arcaneSigil.Hide(); }
    public void CancelArcane()
    {
        if (!pendingArcane) return;
        pendingCast = pendingArcane = arcaneHeld = arcaneRequested = false;
        arcaneRemaining = 0; ClearArcaneFormation(); CastCancelled?.Invoke();
    }
}

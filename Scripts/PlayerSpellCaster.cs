using UnityEngine;
using UnityEngine.InputSystem;

// Aim after the camera follows and after carried objects reach their current positions.
[DefaultExecutionOrder(30)]
[DisallowMultipleComponent]
public sealed partial class PlayerSpellCaster : MonoBehaviour
{
    public InputAction BasicAction => PlayerSlotHotkeys.Resolve(gameObject, SkillProgressionDefinition.Fire, castAction?.action);
    public InputAction IceAction => PlayerSlotHotkeys.Resolve(gameObject, SkillProgressionDefinition.Ice, iceAction?.action);
    private PlayerSkillProgression progression;
    public bool FireUnlocked => progression == null || progression.Rank(SkillProgressionDefinition.Fire) > 0;
    public bool IceUnlocked => progression == null || progression.Rank(SkillProgressionDefinition.Ice) > 0;
    public bool CanChargeFire => progression == null || progression.Stats(SkillProgressionDefinition.Fire)?.fireCharging == true;
    public int MaximumIceSpikes => progression == null ? 3 : progression.Stats(SkillProgressionDefinition.Ice)?.iceSpikes ?? 1;
    [Header("References")]
    [SerializeField] private InputActionReference castAction;
    [SerializeField] private Camera aimCamera;
    [SerializeField] private FireProjectile projectilePrefab;
    [SerializeField] private InputActionReference iceAction;
    [SerializeField] private IceProjectile iceProjectilePrefab;
    [SerializeField, Tooltip("Optional animated muzzle, such as the tip of a hand-held staff.")]
    private Transform spellOrigin;
    public Transform SpellOrigin => spellOrigin;
    public Camera AimCamera => aimCamera;
    public Mesh IceVisualMesh => iceProjectilePrefab != null ? iceProjectilePrefab.GetComponentInChildren<MeshFilter>()?.sharedMesh : null;
    public IceProjectile IceProjectilePrefab => iceProjectilePrefab;
    private Transform fireHand;
    private MageLoadoutController mageLoadout;
    public Transform FireMuzzle => mageLoadout != null ? mageLoadout.StaffMuzzle : null;
    public Vector3 BasicFireOrigin => FireMuzzle != null ? FireMuzzle.position : fireHand != null ? fireHand.position + transform.forward * 0.16f : transform.position + Quaternion.Euler(0, aimCamera.transform.eulerAngles.y, 0) * launchOffset;
    // The charged sphere grows in front of the tip rather than swallowing
    // the shaft. Quick Firebolt launches exactly at the staff muzzle.
    public Vector3 FireballOrigin
    {
        get
        {
            if (FireMuzzle == null) return fireHand != null ? fireHand.position + transform.forward *
                (FireChargeVisual.HeldDiameter(ChargeFraction) * .68f + .1f) : BasicFireOrigin;
            if (!IsCharging) return BasicFireOrigin;
            Vector3 direction = AimPoint - BasicFireOrigin;
            if (direction.sqrMagnitude < .0001f) direction = transform.forward;
            return BasicFireOrigin + direction.normalized * (FireChargeVisual.HeldDiameter(ChargeFraction) * .625f + .03f);
        }
    }
    public Vector3 AimPoint { get; private set; }

    [Header("Casting")]
    [SerializeField, Min(0f)] private float cooldown = 1f;
    [SerializeField, Min(0.1f)] private float aimDistance = 50f;
    [SerializeField, Tooltip("Metres from the capsule centre, using camera yaw. Above the carried stone.")]
    private Vector3 launchOffset = new Vector3(0.4f, 0.8f, 0.7f);
    [SerializeField] private bool showCrosshair = true;

    [Header("Reticle")]
    [SerializeField, Min(4f)] private float reticleSize = 18f;
    [SerializeField, Min(0f)] private float reticleGap = 4f;
    [SerializeField, Min(1f)] private float reticleThickness = 2f;
    [SerializeField] private Color reticleColor = Color.white;
    [SerializeField] private Color blockedColor = new Color(1f, 0.25f, 0.15f);

    private bool cursorCapturedBeforeUpdate;
    private bool castRequested;
    private bool iceRequested;
    private bool pendingIce;
    private float nextIceTime;
    [SerializeField, Min(0.1f)] private float iceChargeSeconds = 2f;
    private bool iceFormationActive, iceHeld;
    private float iceStartedAt;
    private int iceReleasedCount;
    private IceChargeVisual iceVisual;
    public bool IsIceCharging => IsIceCasting && iceFormationActive && iceHeld && Time.time - iceStartedAt >= chargeHoldThreshold;
    public int GatheredIceSpikes => !IsIceCasting || !iceFormationActive ? 0 : iceHeld ? Mathf.Clamp(1 + Mathf.FloorToInt((Time.time - iceStartedAt) / (iceChargeSeconds * 0.5f)), 1, MaximumIceSpikes) : iceReleasedCount;
    public event System.Action IceReleased;
    public event System.Action<bool> QuickCastCommitted;
    public PlayerCombatFeedback Feedback { get; private set; }
    private string aimStatusKey;
    public string AimStatus { get => aimStatusKey==null?null:RiftText.Resolve(aimStatusKey); private set => aimStatusKey=RiftText.SourceKey(value); }
    public Vector3 FlightImpactPoint { get; private set; }
    private RaycastHit[] aimHits = new RaycastHit[32];
    private Collider[] aimOverlaps = new Collider[16];
    public Vector3 IceSpikeOrigin(int index)
    {
        var yaw = Quaternion.Euler(0, aimCamera.transform.eulerAngles.y, 0);
        var offset = index == 0 ? new Vector3(0, 1.9f, 0.2f) : new Vector3(index == 1 ? -0.85f : 0.85f, 1.65f, 0.2f);
        return transform.position + yaw * offset;
    }
    [SerializeField, Min(0.5f)] private float iceCooldown = 3f;
    [SerializeField, Min(0f)] private float iceWindup = 0.38f;
    public bool IsIceCasting => pendingCast && pendingIce;
    public float IceCooldownRemaining => Mathf.Max(0f, nextIceTime - Time.time);
    internal void RestoreRunCooldowns(float fire, float ice, float arcane)
    {
        nextCastTime = Time.time + fire; nextIceTime = Time.time + ice; nextArcaneTime = Time.time + arcane;
    }
    public float BasicCooldownRemaining => Mathf.Max(0f, nextCastTime - Time.time);
    public float BasicCooldownDuration => cooldown * (progression?.Stats(SkillProgressionDefinition.Fire)?.cooldownMultiplier ?? 1);
    public float IceCooldownDuration => iceCooldown * (progression?.Stats(SkillProgressionDefinition.Ice)?.cooldownMultiplier ?? 1);
    public bool IsAimBlocked => aimBlocked;
    public bool ShowCrosshair => showCrosshair;
    private float nextCastTime;
    [SerializeField, Min(0f), Tooltip("Delay to match the casting gesture. Zero preserves immediate casting.")]
    private float castWindup;
    private bool pendingCast;
    private float releaseAt;
    public bool IsCasting => pendingCast;
    [SerializeField, Min(0f), Tooltip("Keep camera aim and strafe facing for this many seconds after casting ends.")]
    private float combatAimDuration = 2f;
    private float combatAimUntil;
    // Input is visible before casting begins in LateUpdate, so the camera must
    // already preserve aim on the frame the attack button is pressed.
    public bool IsAiming => IsActivelyAiming || isActiveAndEnabled && Time.time < combatAimUntil;
    public bool IsActivelyAiming => isActiveAndEnabled && (pendingCast ||
        Application.isFocused && !PlayerPauseMenu.BlocksGameplay && cursorCapturedBeforeUpdate &&
        Cursor.lockState == CursorLockMode.Locked &&
        (PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Fire) && BasicAction != null && BasicAction.WasPressedThisFrame() ||
         PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Ice) && IceAction != null && IceAction.WasPressedThisFrame() ||
         PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Arcane) && ArcaneAction != null && ArcaneAction.WasPressedThisFrame()));

    private void PreserveCombatAim() => combatAimUntil = Time.time + combatAimDuration;
    [SerializeField, Min(0.1f)] private float fullChargeSeconds = 2f;
    [SerializeField, Min(0.05f)] private float chargeHoldThreshold = 0.25f;
    private bool attackHeld;
    private bool chargeCast, chargeReleaseRequested;
    private float chargeStartedAt, releasedCharge;
    private FireChargeVisual chargeVisual;
    public bool IsCharging => pendingCast && chargeCast && !pendingIce && !pendingArcane;
    public float ChargeFraction => IsCharging ? chargeReleaseRequested ? releasedCharge : Mathf.Clamp01((Time.time - chargeStartedAt) / fullChargeSeconds) : 0f;
    public event System.Action FireReleased;
    public event System.Action CastStarted;
    public event System.Action IceCastStarted;
    public event System.Action CastCancelled;
    private Vector3 launchOrigin;
    private Vector3 castDirection;
    private bool launchBlocked;
    private bool aimBlocked;

    private void Awake()
    {
        progression = GetComponent<PlayerSkillProgression>();
        mageLoadout = GetComponent<MageLoadoutController>();
        Feedback = GetComponent<PlayerCombatFeedback>();
        if (Feedback == null) Feedback = gameObject.AddComponent<PlayerCombatFeedback>();
        var animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman) fireHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (castAction == null || castAction.action == null || aimCamera == null || projectilePrefab == null)
        {
            Debug.LogError("Assign an Attack action, aim camera, and projectile prefab to Player Spell Caster.", this);
            enabled = false;
        }
    }

    private void OnEnable() { InputSystem.onAfterUpdate += CaptureCursorState; ArcaneAction?.Enable(); }

    // Input updates precede camera Update. A click used to capture the cursor is not a cast.
    private void CaptureCursorState() => cursorCapturedBeforeUpdate = Cursor.lockState == CursorLockMode.Locked;

    private void Update()
    {
        CaptureArcaneInput();
        if (IsArcaneCasting) return;
        if (pendingCast && (!Application.isFocused || Cursor.lockState != CursorLockMode.Locked ||
            PlayerSlotHotkeys.CancelPressed(gameObject)))
        {
            if (pendingIce && iceFormationActive) CancelIceCharge(); else if (!pendingIce) CancelCharge();
            castRequested = iceRequested = false;
            return;
        }
        if (IsIceCasting && iceFormationActive && iceHeld)
        {
            if (!Application.isFocused || Cursor.lockState != CursorLockMode.Locked ||
                PlayerSlotHotkeys.CancelPressed(gameObject)) { CancelIceCharge(); return; }
            if (IceAction.WasReleasedThisFrame() || !IceAction.IsPressed()) RequestIceRelease();
        }
        if (pendingCast && !pendingIce && attackHeld)
        {
            if (!Application.isFocused || Cursor.lockState != CursorLockMode.Locked ||
                PlayerSlotHotkeys.CancelPressed(gameObject)) { CancelCharge(); return; }
            if (BasicAction.WasReleasedThisFrame() || !BasicAction.IsPressed())
            {
                if (!chargeCast && Time.time - chargeStartedAt >= chargeHoldThreshold) EnableCharge();
                ReleaseAttackHold();
            }
            else if (!chargeCast && Time.time - chargeStartedAt >= chargeHoldThreshold) EnableCharge();
        }
        castRequested = PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Fire) && Application.isFocused && Time.deltaTime > 0f &&
            cursorCapturedBeforeUpdate && Cursor.lockState == CursorLockMode.Locked &&
            Time.time >= nextCastTime && BasicAction.WasPressedThisFrame();
        iceRequested = PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Ice) && Application.isFocused && Time.deltaTime > 0f &&
            cursorCapturedBeforeUpdate && Cursor.lockState == CursorLockMode.Locked &&
            IceAction != null && IceAction.WasPressedThisFrame();
    }

    private void LateUpdate()
    {
        if (PlayerPauseMenu.BlocksGameplay) return;
        if (pendingCast) PreserveCombatAim();
        GetComponent<PlayerLocomotionAnimator>()?.SynchronizeStaffAttachmentForCasting();
        RefreshAim();
        if (arcaneRequested)
        {
            arcaneRequested = castRequested = iceRequested = false;
            if (TryBeginArcaneAttack() && !ArcaneAction.IsPressed()) RequestArcaneRelease();
        }
        if (IsArcaneCasting) { AdvanceArcane(); return; }
        // A simultaneous key and click selects the special once, never both spells.
        if (iceRequested)
        {
            iceRequested = false;
            castRequested = false;
            if (TryBeginIceAttack() && !IceAction.IsPressed()) RequestIceRelease();
        }
        else if (castRequested)
        {
            castRequested = false;
            if (TryBeginAttack() && !BasicAction.IsPressed()) ReleaseAttackHold();
        }
        if (iceFormationActive && IsIceCasting)
            iceVisual.Refresh(this, GatheredIceSpikes, Time.time - iceStartedAt, iceChargeSeconds * 0.5f);
        if (!pendingCast || Time.time < releaseAt || attackHeld || iceHeld || IsCharging && !chargeReleaseRequested) return;
        bool releaseIce = pendingIce;
        bool releaseFormation = releaseIce && iceFormationActive;
        int spikeCount = releaseFormation ? GatheredIceSpikes : 1;
        bool blocked = launchBlocked;
        if (releaseFormation) for (int i = 0; i < spikeCount; i++) if (!IceOriginClear(IceSpikeOrigin(i))) blocked = true;
        float charge = chargeCast ? releasedCharge : 0f;
        pendingCast = false;
        pendingIce = false;
        chargeCast = false;
        attackHeld = false;
        if (chargeVisual != null) chargeVisual.gameObject.SetActive(false);
        if (iceVisual != null) iceVisual.gameObject.SetActive(false);
        iceFormationActive = iceHeld = false;
        // Aim and obstruction are refreshed at release, after movement and camera follow.
        if (blocked)
        {
            if (releaseIce) nextIceTime = Time.time; else nextCastTime = Time.time;
            PlayerCombatFeedback.Report(transform, CombatFeedbackKind.Blocked);
            CastCancelled?.Invoke(); return;
        }
        if (releaseIce)
        {
            var volley = releaseFormation && spikeCount == 3 ? new IceVolley() : null;
            for (int i = 0; i < spikeCount; i++)
            {
                Vector3 origin = releaseFormation ? IceSpikeOrigin(i) : launchOrigin;
                Vector3 direction = releaseFormation ? (AimPoint - origin).normalized : castDirection;
                IceProjectile spike = Instantiate(iceProjectilePrefab, origin, Quaternion.LookRotation(direction));
                spike.Launch(transform, volley, progression?.Stats(SkillProgressionDefinition.Ice)?.damageMultiplier ?? 1);
            }
            nextIceTime = Time.time + IceCooldownDuration;
            IceReleased?.Invoke();
        }
        else
        {
            FireProjectile projectile = Instantiate(projectilePrefab, launchOrigin, Quaternion.LookRotation(castDirection));
            projectile.Launch(transform, charge, progression?.Stats(SkillProgressionDefinition.Fire)?.damageMultiplier ?? 1);
            nextCastTime = Time.time + BasicCooldownDuration;
            FireReleased?.Invoke();
        }
    }

    public bool TryBeginAttack()
    {
        if (!TryBeginCast()) return false;
        if (!CanChargeFire) { CommitQuickCast(false); return true; }
        attackHeld = true;
        chargeReleaseRequested = false;
        chargeStartedAt = Time.time;
        releasedCharge = 0;
        var animation = GetComponent<PlayerLocomotionAnimator>();
        releaseAt = Time.time + Mathf.Max(castWindup, animation != null ? animation.FireHoldDelay : 0);
        return true;
    }

    // Scripted callers can deliberately start charging without waiting for input.
    public bool TryBeginCharge()
    {
        if (!CanChargeFire) return false;
        if (!TryBeginAttack()) return false;
        EnableCharge();
        return true;
    }

    private void EnableCharge() { if (CanChargeFire) chargeCast = true; }

    private void ReleaseAttackHold()
    {
        if (chargeCast) RequestChargeRelease();
        else if (attackHeld) CommitQuickCast(false);
        attackHeld = false;
    }

    private void CommitQuickCast(bool ice)
    {
        releaseAt = Time.time + Mathf.Max(0.02f, (releaseAt - Time.time) / 2.2f);
        QuickCastCommitted?.Invoke(ice);
    }

    private void ShowHandFire()
    {
        if (chargeVisual == null)
        {
            var node = new GameObject("Fireball charge in hand");
            node.transform.SetParent(transform, false);
            chargeVisual = node.AddComponent<FireChargeVisual>();
            chargeVisual.Initialize(this);
        }
        chargeVisual.gameObject.SetActive(true);
    }

    public bool RequestChargeRelease()
    {
        if (!IsCharging || chargeReleaseRequested) return false;
        releasedCharge = ChargeFraction;
        chargeReleaseRequested = true;
        attackHeld = false;
        return true;
    }

    public void CancelCharge()
    {
        if (pendingArcane) { CancelArcane(); return; }
        if (!pendingCast || pendingIce) return;
        pendingCast = chargeCast = chargeReleaseRequested = false;
        attackHeld = castRequested = false;
        if (chargeVisual != null) chargeVisual.gameObject.SetActive(false);
        nextCastTime = Time.time;
        CastCancelled?.Invoke();
    }

    public bool TryBeginCast()
    {
        if (GetComponent<ThirdPersonPlayerController>()?.IsRolling == true) return false;
        if (!FireUnlocked || !PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Fire) || PlayerPauseMenu.BlocksGameplay) return false;
        if (!isActiveAndEnabled || GetComponent<PlayerCombatHealth>()?.IsDead == true || pendingCast ||
            GetComponent<MageUltimateEffect>()?.BlocksPlayerActions == true || GetComponent<PlayerMageSkills>()?.IsBusy == true || GetComponent<PlayerMagicShield>() is PlayerMagicShield shield && (shield.IsCasting || shield.IsRaised) || Time.time < nextCastTime) return false;
        pendingIce = false;
        chargeCast = attackHeld = chargeReleaseRequested = false;
        RefreshAim();
        if (launchBlocked) { PlayerCombatFeedback.Report(transform, CombatFeedbackKind.Blocked); return false; }
        pendingCast = true;
        PreserveCombatAim();
        releaseAt = Time.time + castWindup;
        nextCastTime = Time.time + Mathf.Max(BasicCooldownDuration, castWindup);
        CastStarted?.Invoke();
        ShowHandFire();
        return true;
    }

    public bool TryBeginIceCast()
    {
        if (GetComponent<ThirdPersonPlayerController>()?.IsRolling == true) return false;
        if (!IceUnlocked || !PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Ice) || PlayerPauseMenu.BlocksGameplay) return false;
        if (!isActiveAndEnabled || GetComponent<PlayerCombatHealth>()?.IsDead == true || pendingCast ||
            GetComponent<MageUltimateEffect>()?.BlocksPlayerActions == true || GetComponent<PlayerMageSkills>()?.IsBusy == true || GetComponent<PlayerMagicShield>() is PlayerMagicShield shield && (shield.IsCasting || shield.IsRaised) || iceProjectilePrefab == null || Time.time < nextIceTime) return false;
        pendingIce = true;
        RefreshAim();
        if (launchBlocked) { pendingIce = false; PlayerCombatFeedback.Report(transform, CombatFeedbackKind.Blocked); return false; }
        pendingCast = true;
        PreserveCombatAim();
        releaseAt = Time.time + iceWindup;
        nextIceTime = Time.time + Mathf.Max(IceCooldownDuration, iceWindup);
        IceCastStarted?.Invoke();
        return true;
    }

    public bool TryBeginIceAttack()
    {
        // Preserve the ordinary scripted cast API, while input uses overhead spikes.
        if (pendingCast) return false;
        iceFormationActive = true;
        if (!TryBeginIceCast()) { iceFormationActive = false; return false; }
        iceHeld = true;
        iceStartedAt = Time.time;
        iceReleasedCount = 1;
        var driver = GetComponent<PlayerLocomotionAnimator>();
        releaseAt = Time.time + Mathf.Max(iceWindup, driver != null ? driver.IceHoldDelay : 0);
        if (iceVisual == null)
        {
            var node = new GameObject("Overhead gathered ice spikes");
            node.transform.SetParent(transform, false);
            iceVisual = node.AddComponent<IceChargeVisual>();
            iceVisual.Initialize(iceProjectilePrefab);
        }
        iceVisual.gameObject.SetActive(true);
        iceVisual.Refresh(this, 1, 0, iceChargeSeconds * 0.5f);
        return true;
    }

    public bool RequestIceRelease()
    {
        if (!IsIceCasting || !iceFormationActive || !iceHeld) return false;
        iceReleasedCount = GatheredIceSpikes;
        if (Time.time - iceStartedAt < chargeHoldThreshold) CommitQuickCast(true);
        iceHeld = false;
        return true;
    }

    public void CancelIceCharge()
    {
        if (!IsIceCasting || !iceFormationActive) return;
        pendingCast = pendingIce = iceFormationActive = iceHeld = iceRequested = false;
        if (iceVisual != null) iceVisual.gameObject.SetActive(false);
        nextIceTime = Time.time;
        CastCancelled?.Invoke();
    }

    private bool IceOriginClear(Vector3 origin)
    {
        Vector3 direction = (AimPoint - origin).normalized;
        int count;
        while ((count = Physics.OverlapCapsuleNonAlloc(origin - direction * 0.42f, origin + direction * 0.82f,
            iceProjectilePrefab.Radius, aimOverlaps, iceProjectilePrefab.CollisionLayers, QueryTriggerInteraction.Ignore)) == aimOverlaps.Length)
            System.Array.Resize(ref aimOverlaps, aimOverlaps.Length * 2);
        for (int i = 0; i < count; i++)
        {
            var hit = aimOverlaps[i];
            if (FireProjectile.IsSolidTarget(hit, transform)) return false;
        }
        count = QuerySweep(transform.position, iceProjectilePrefab.Radius, (origin - transform.position).normalized,
            Vector3.Distance(origin, transform.position), iceProjectilePrefab.CollisionLayers);
        for (int i = 0; i < count; i++)
        {
            var hit = aimHits[i];
            if (FireProjectile.IsSolidTarget(hit.collider, transform)) return false;
        }
        return true;
    }

    private void RefreshAim() => RefreshAimForSpell(false);

    private void RefreshAimForSpell(bool arcaneAim)
    {
        bool useArcane = (arcaneAim || pendingArcane) && arcaneProjectilePrefab != null;
        float projectileRadius = useArcane ? arcaneProjectilePrefab.Radius : pendingIce && iceProjectilePrefab != null ? iceProjectilePrefab.Radius : projectilePrefab.Radius * Mathf.Lerp(1f, 2f, ChargeFraction);
        LayerMask layers = useArcane ? Physics.DefaultRaycastLayers : pendingIce && iceProjectilePrefab != null ? iceProjectilePrefab.CollisionLayers : projectilePrefab.CollisionLayers;
        Ray view = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        Vector3 aimPoint = view.GetPoint(aimDistance);
        Collider aimedCollider = null;
        float nearest = aimDistance;
        int count = QueryRay(view, aimDistance, layers);
        for (int i = 0; i < count; i++)
        {
            var hit = aimHits[i];
            if (FireProjectile.IsSolidTarget(hit.collider, transform) && hit.distance < nearest)
            {
                nearest = hit.distance;
                aimPoint = hit.point;
                aimedCollider = hit.collider;
            }
        }

        Quaternion yaw = Quaternion.Euler(0f, aimCamera.transform.eulerAngles.y, 0f);
        AimPoint = aimPoint;
        launchOrigin = useArcane ? ArcaneOrbOrigin(0) : pendingIce ? iceFormationActive ? IceSpikeOrigin(0) : spellOrigin != null ? spellOrigin.position : transform.position + yaw * launchOffset : FireballOrigin;
        Vector3 fromPlayer = launchOrigin - transform.position;
        Vector3 direction = aimPoint - launchOrigin;
        castDirection = direction.normalized;
        launchBlocked = direction.sqrMagnitude < 0.0001f || Vector3.Dot(castDirection, view.direction) <= 0f;
        // Reject obstructed launches, including a muzzle embedded in a wall.
        count = QueryOverlap(launchOrigin, projectileRadius, layers);
        for (int i = 0; i < count; i++)
        {
            var hit = aimOverlaps[i];
            if (FireProjectile.IsSolidTarget(hit, transform)) launchBlocked = true;
        }
        count = QuerySweep(transform.position, projectileRadius, fromPlayer.normalized, fromPlayer.magnitude, layers);
        for (int i = 0; i < count; i++)
        {
            var hit = aimHits[i];
            if (FireProjectile.IsSolidTarget(hit.collider, transform)) launchBlocked = true;
        }

        if (iceFormationActive && IsIceCasting)
            for (int i = 0; i < GatheredIceSpikes; i++) if (!IceOriginClear(IceSpikeOrigin(i))) launchBlocked = true;

        aimBlocked = launchBlocked;
        FlightImpactPoint = AimPoint;
        AimStatus = launchBlocked ? pendingIce ? RiftText.Get("gameplay.ice_formation_blocked") : RiftText.Get("gameplay.hand_blocked") : "";
        if (launchBlocked) return;
        // A visible camera target can still be obstructed from the firing origin.
        float nearestFlightHit = direction.magnitude;
        Collider firstFlightCollider = null;
        count = QuerySweep(launchOrigin, projectileRadius, castDirection, direction.magnitude, layers);
        for (int i = 0; i < count; i++)
        {
            var hit = aimHits[i];
            if (FireProjectile.IsSolidTarget(hit.collider, transform) && hit.distance < nearestFlightHit)
            {
                nearestFlightHit = hit.distance;
                firstFlightCollider = hit.collider;
                FlightImpactPoint = hit.point;
            }
        }
        var aimedEnemy = aimedCollider != null ? aimedCollider.GetComponentInParent<EnemyHealth>() : null;
        bool sameEnemy = aimedEnemy != null && firstFlightCollider != null && firstFlightCollider.GetComponentInParent<EnemyHealth>() == aimedEnemy;
        aimBlocked = firstFlightCollider != null && firstFlightCollider != aimedCollider && !sameEnemy;
        if (aimBlocked) AimStatus = RiftText.Get("gameplay.shot_will_hit_cover");
        else if (aimedEnemy != null)
        {
            float range = pendingIce ? iceProjectilePrefab.MaximumRange : projectilePrefab.MaximumRange;
            if (direction.magnitude > range) { aimBlocked = true; AimStatus = RiftText.Get("gameplay.out_of_range_2"); }
            else AimStatus = aimedEnemy.GetComponent<EnemyShield>()?.IsActive == true ? RiftText.Get("gameplay.shielded_target") : "";
        }
    }

    private int QueryRay(Ray ray, float distance, LayerMask layers)
    {
        int count;
        while ((count = Physics.RaycastNonAlloc(ray, aimHits, distance, layers, QueryTriggerInteraction.Ignore)) == aimHits.Length)
            System.Array.Resize(ref aimHits, aimHits.Length * 2);
        return count;
    }
    private int QueryOverlap(Vector3 center, float radius, LayerMask layers)
    {
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(center, radius, aimOverlaps, layers, QueryTriggerInteraction.Ignore)) == aimOverlaps.Length)
            System.Array.Resize(ref aimOverlaps, aimOverlaps.Length * 2);
        return count;
    }
    private int QuerySweep(Vector3 origin, float radius, Vector3 direction, float distance, LayerMask layers)
    {
        if (distance < 0.0001f) return 0;
        int count;
        while ((count = Physics.SphereCastNonAlloc(origin, radius, direction, aimHits, distance, layers, QueryTriggerInteraction.Ignore)) == aimHits.Length)
            System.Array.Resize(ref aimHits, aimHits.Length * 2);
        return count;
    }

    private void OnDisable()
    {
        combatAimUntil = 0f;
        CancelArcane();
        ClearArcaneFormation();
        ArcaneAction?.Disable();
        InputSystem.onAfterUpdate -= CaptureCursorState;
        castRequested = false;
        iceRequested = false;
        cursorCapturedBeforeUpdate = false;
        pendingCast = false;
        pendingIce = false;
        chargeCast = chargeReleaseRequested = false;
        attackHeld = false;
        if (chargeVisual != null) chargeVisual.gameObject.SetActive(false);
        iceFormationActive = iceHeld = false;
        if (iceVisual != null) iceVisual.gameObject.SetActive(false);
        CastCancelled?.Invoke();
    }


    private void OnValidate()
    {
        cooldown = Mathf.Max(0f, cooldown);
        castWindup = Mathf.Max(0f, castWindup);
        fullChargeSeconds = Mathf.Max(0.1f, fullChargeSeconds);
        chargeHoldThreshold = Mathf.Clamp(chargeHoldThreshold, 0.05f, fullChargeSeconds);
        iceCooldown = Mathf.Max(0.5f, iceCooldown);
        iceWindup = Mathf.Max(0f, iceWindup);
        iceChargeSeconds = Mathf.Max(0.1f, iceChargeSeconds);
        aimDistance = Mathf.Max(0.1f, aimDistance);
        reticleSize = Mathf.Max(4f, reticleSize);
        reticleGap = Mathf.Clamp(reticleGap, 0f, reticleSize * 0.5f - 1f);
        reticleThickness = Mathf.Max(1f, reticleThickness);
    }
}

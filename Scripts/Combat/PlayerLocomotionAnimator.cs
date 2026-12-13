using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(40)]
[RequireComponent(typeof(CharacterController))]
[DisallowMultipleComponent]
public sealed partial class PlayerLocomotionAnimator : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField, Min(1f)] private float extendedIdleDelay = 60f;
    private CharacterController controller;
    private ThirdPersonPlayerController movement;
    private PlayerSpellCaster caster;
    private PlayerInteractor interactor;
    [SerializeField] private InputActionReference tauntAction;
    private PlayerCombatHealth health;
    private PlayerMagicShield shield;
    private PlayerMageSkills skills;
    private bool taunting;
    public bool IsTaunting => taunting;
    public bool CanPlayRoll => animator != null && animator.HasState(0, Animator.StringToHash("RollStand")) &&
        animator.HasState(0, Animator.StringToHash("RollFall"));
    public float DeathDuration => animator == null ? 1.25f : System.Array.Find(animator.runtimeAnimatorController.animationClips, c => c.name == "Death")?.length + 0.3f ?? 1.25f;
    private bool extendedController;
    private bool directionalController;
    private bool strafeController;
    private float idleSeconds;
    private bool jumpPending, runningJump;
    private bool hasJumpPhase;
    private bool castLayerPending;
    private bool firePoseHeld, hasFirePlayback;
    private bool rockAnimation, rockThrowing, hasRockAnimation;
    public float FireHoldDelay { get; private set; }
    private bool icePoseHeld, hasIcePlayback;
    private float iceAnimationLength;
    public float IceHoldDelay { get; private set; }
    private int damageLayer = -1;
    private bool damagePending;
    public float IdleSeconds => idleSeconds;
    private static readonly int Speed = Animator.StringToHash("Speed");
    private static readonly int MoveSpeed = Animator.StringToHash("MoveSpeed");
    private static readonly int StrafeSpeed = Animator.StringToHash("StrafeSpeed");
    private static readonly int Grounded = Animator.StringToHash("Grounded");
    private static readonly int ExtendedIdle = Animator.StringToHash("ExtendedIdle");
    private static readonly int VerticalSpeed = Animator.StringToHash("VerticalSpeed");
    private static readonly int Cast = Animator.StringToHash("Cast");
    private static readonly int IceCast = Animator.StringToHash("IceCast");
    private static readonly int JumpPlayback = Animator.StringToHash("JumpPlayback");
    private static readonly int JumpPhase = Animator.StringToHash("JumpPhase");

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        movement = GetComponent<ThirdPersonPlayerController>();
        caster = GetComponent<PlayerSpellCaster>();
        interactor = GetComponent<PlayerInteractor>();
        health = GetComponent<PlayerCombatHealth>();
        shield = GetComponent<PlayerMagicShield>();
        skills = GetComponent<PlayerMageSkills>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null) return;
        if (GetComponent<MageRunPoseDriver>() == null) gameObject.AddComponent<MageRunPoseDriver>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var parameter in animator.parameters)
        {
            if (parameter.name == "FirePlayback") hasFirePlayback = true;
            if (parameter.name == "IcePlayback") hasIcePlayback = true;
            if (parameter.nameHash == ExtendedIdle) extendedController = true;
            if (parameter.nameHash == MoveSpeed) directionalController = true;
            if (parameter.nameHash == StrafeSpeed) strafeController = true;
            if (parameter.nameHash == JumpPhase) hasJumpPhase = true;
        }
        if (extendedController) animator.SetLayerWeight(1, 0f);
        hasRockAnimation = animator.HasState(1, Animator.StringToHash("RockLift"));
        hasCuratedAnimations = animator.HasState(1, Animator.StringToHash("SpellFireEnter"));
        fireGestureLayer = animator.GetLayerIndex("Fire Conjuration");
        arcaneGestureLayer = animator.GetLayerIndex("Arcane Conjuration");
        if (arcaneGestureLayer >= 0) animator.SetLayerWeight(arcaneGestureLayer, 0);
        if (fireGestureLayer >= 0) animator.SetLayerWeight(fireGestureLayer, 0);
        hasCuratedAnimations |= fireGestureLayer >= 0;
        var fireClip = System.Array.Find(animator.runtimeAnimatorController.animationClips, c => c.name == "WandCast");
        FireHoldDelay = fireClip != null ? fireClip.length * 0.35f / 2f + 0.05f : 0.38f;
        if (hasCuratedAnimations) FireHoldDelay = 0.36f;
        var iceClip = System.Array.Find(animator.runtimeAnimatorController.animationClips, c => c.name == "FireCast");
        iceAnimationLength = iceClip != null ? iceClip.length : 2.2f;
        IceHoldDelay = iceClip != null ? iceClip.length * 0.35f / 2f + 0.05f : 0.38f;
        damageLayer = animator.GetLayerIndex("Damage Reaction");
        if (damageLayer >= 0) animator.SetLayerWeight(damageLayer, 0f);
        InitializeStaffStance();
    }

    private void OnEnable()
    {
        if (movement != null) movement.JumpStarted += OnJump;
        if (movement != null) { movement.RollStarted += OnRoll; movement.RollFinished += EndRoll; }
        if (health != null) health.Damaged += OnDamage;
        if (caster != null) { caster.CastStarted += OnCast; caster.IceCastStarted += OnIceCast; caster.CastCancelled += CancelCast; }
        if (caster != null) caster.FireReleased += ResumeFire;
        if (caster != null) caster.IceReleased += ResumeIce;
        if (caster != null) caster.QuickCastCommitted += OnQuickCast;
        if (interactor != null) interactor.InteractionRequested += ResetIdle;
        if (shield != null) shield.CastStarted += OnShieldCast;
        if (skills != null) { skills.CastStarted += OnSkillCast; skills.CastCancelled += CancelCast; skills.RockReleased += ResumeFire; }
        if (skills != null) skills.RockThrowStarted += OnRockThrow;
    }

    private void OnDisable()
    {
        if (movement != null) movement.JumpStarted -= OnJump;
        if (movement != null) { movement.RollStarted -= OnRoll; movement.RollFinished -= EndRoll; }
        if (health != null) health.Damaged -= OnDamage;
        if (caster != null) { caster.CastStarted -= OnCast; caster.IceCastStarted -= OnIceCast; caster.CastCancelled -= CancelCast; }
        if (caster != null) caster.FireReleased -= ResumeFire;
        if (caster != null) caster.IceReleased -= ResumeIce;
        if (caster != null) caster.QuickCastCommitted -= OnQuickCast;
        if (interactor != null) interactor.InteractionRequested -= ResetIdle;
        if (shield != null) shield.CastStarted -= OnShieldCast;
        if (skills != null) { skills.CastStarted -= OnSkillCast; skills.CastCancelled -= CancelCast; skills.RockReleased -= ResumeFire; }
        if (skills != null) skills.RockThrowStarted -= OnRockThrow;
        idleSeconds = 0f;
        jumpPending = false;
        CancelCast();
        ClearDamage();
    }

    private void OnJump(bool running)
    {
        StopTaunt();
        jumpPending = true;
        runningJump = running;
        if (extendedController && animator != null && movement != null)
            animator.SetFloat(JumpPlayback, 2f / Mathf.Max(0.1f, movement.JumpFlightDuration));
        ResetIdle();
    }

    private void OnRoll(bool landing)
    {
        StopTaunt(); ResetIdle(); CancelCast(); ClearDamage(); jumpPending = false;
        animator.CrossFadeInFixedTime(landing ? "RollFall" : "RollStand", .035f, 0, 0);
    }
    private void EndRoll()
    {
        if (animator == null || health != null && health.IsDead) return;
        bool grounded = controller.enabled && controller.isGrounded;
        animator.SetBool(Grounded, grounded);
        animator.CrossFadeInFixedTime(grounded ? "Locomotion" : "Airborne", .08f, 0);
    }

    private void ResetIdle()
    {
        idleSeconds = 0f;
        if (extendedController && animator != null) animator.SetBool(ExtendedIdle, false);
    }

    private void OnCast()
    {
        if (BeginStaffStance()) return;
        OnLegacyCast();
    }

    private void OnLegacyCast()
    {
        if (hasCuratedAnimations) { BeginCurated(caster != null && caster.IsArcaneCasting ? Gesture.Arcane : Gesture.Fire); return; }
        ResumeIce();
        ResumeFire();
        StopTaunt();
        ResetIdle();
        if (extendedController && animator != null)
        {
            castLayerPending = true;
            animator.SetLayerWeight(1, 1f);
            animator.ResetTrigger(IceCast);
            animator.SetTrigger(Cast);
        }
    }
    private void OnSkillCast(MageSkillType skill)
    {
        if (hasCuratedAnimations && skill == MageSkillType.BlinkStep) { BeginCurated(Gesture.Blink); return; }
        if (skill == MageSkillType.WindGust && hasRockAnimation)
        {
            StopTaunt(); ResetIdle(); CancelCast();
            rockAnimation = true; rockThrowing = false;
            animator.SetLayerWeight(1, 1f);
            animator.CrossFadeInFixedTime("RockLift", 0.12f, 1, 0.3f);
            return;
        }
        if (skill != MageSkillType.StoneWall && skill != MageSkillType.GraspingRoots) { OnLegacyCast(); return; }
        StopTaunt();
        ResetIdle();
        if (!extendedController || animator == null) return;
        CancelCast();
        castLayerPending = true;
        animator.SetLayerWeight(1, 1f);
        animator.SetTrigger(skill == MageSkillType.StoneWall ? "WallCast" : "RootsCast");
    }

    private void OnDamage()
    {
        if (animator == null || damageLayer < 0 || health.IsDead || movement != null && movement.IsRolling) return;
        StopTaunt();
        ResetIdle();
        damagePending = true;
        animator.SetLayerWeight(damageLayer, 1f);
        animator.SetTrigger("DamageReaction");
    }

    private void ClearDamage()
    {
        damagePending = false;
        if (animator == null || damageLayer < 0 || !animator.isActiveAndEnabled) return;
        animator.ResetTrigger("DamageReaction");
        animator.Play("Empty", damageLayer, 0);
        animator.SetLayerWeight(damageLayer, 0);
    }

    private void CancelCast()
    {
        StopStaffStance();
        if (animator != null && animator.isActiveAndEnabled && arcaneGestureLayer >= 0)
        {
            animator.Play("Empty", arcaneGestureLayer, 0);
            animator.SetLayerWeight(arcaneGestureLayer, 0);
        }
        if (animator != null && animator.isActiveAndEnabled && fireGestureLayer >= 0)
        {
            animator.Play("Empty", fireGestureLayer, 0);
            animator.SetLayerWeight(fireGestureLayer, 0);
        }
        gesture = Gesture.None;
        gestureState = null;
        rockAnimation = rockThrowing = false;
        ResumeFire();
        ResumeIce();
        if (!extendedController || animator == null || !animator.isActiveAndEnabled) return;
        animator.ResetTrigger(Cast);
        animator.ResetTrigger(IceCast);
        animator.ResetTrigger("ShieldCast");
        animator.ResetTrigger("WallCast");
        animator.ResetTrigger("RootsCast");
        animator.Play("Empty", 1, 0f);
        animator.SetLayerWeight(1, 0f);
        castLayerPending = false;
    }

    private void OnIceCast()
    {
        if (BeginStaffStance()) return;
        if (hasCuratedAnimations) CancelCast();
        gesture = Gesture.None; gestureState = null;
        ResumeFire();
        ResumeIce();
        StopTaunt();
        ResetIdle();
        if (!extendedController || animator == null) return;
        castLayerPending = true;
        animator.ResetTrigger(Cast);
        animator.SetLayerWeight(1, 1f);
        animator.SetTrigger(IceCast);
    }

    private void OnShieldCast()
    {
        if (hasCuratedAnimations) { BeginCurated(Gesture.Shield); return; }
        StopTaunt();
        ResetIdle();
        CancelCast();
        castLayerPending = true;
        animator.SetLayerWeight(1, 1f);
        animator.SetTrigger("ShieldCast");
    }

    public bool TryTaunt()
    {
        if (movement != null && movement.IsRolling) return false;
        if (!isActiveAndEnabled || animator == null || health != null && health.IsDead ||
            movement != null && movement.HasMovementInput || caster != null && caster.IsCasting ||
            shield != null && (shield.IsCasting || shield.IsRaised) || skills != null && skills.IsBusy || !controller.isGrounded) return false;
        CancelCast();
        ResetIdle();
        taunting = true;
        animator.CrossFadeInFixedTime("Taunt", 0.1f, 0, 0f);
        return true;
    }

    private void StopTaunt()
    {
        if (!taunting) return;
        taunting = false;
        animator.CrossFadeInFixedTime("Locomotion", 0.08f, 0);
    }

    public void PlayDeath()
    {
        taunting = false;
        jumpPending = false;
        CancelCast();
        ClearDamage();
        if (animator != null) animator.CrossFadeInFixedTime("Death", 0.08f, 0, 0f);
    }

    private void Update()
    {
        if (PlayerPauseMenu.BlocksGameplay || health != null && health.IsDead ||
            animator == null || !extendedController || movement != null && movement.IsRolling) return;

        // Movement runs first. Supply the current flight pose before Unity evaluates
        // the Animator, instead of waiting for LateUpdate and displaying it a frame late.
        UpdateJumpAnimation();
    }

    private void UpdateJumpAnimation()
    {
        bool grounded = controller.enabled && controller.isGrounded;
        float verticalSpeed = movement != null ? movement.VerticalVelocity : controller.velocity.y;
        animator.SetBool(Grounded, grounded && !jumpPending);
        animator.SetFloat(VerticalSpeed, verticalSpeed);
        if (hasJumpPhase && movement != null)
        {
            // JumpFlight frames 16..32 tuck both knees most at frame 25.2 (57.5%).
            // Map that authored pose to the physical apex, then extend for landing.
            float phase = Mathf.Clamp01(.5f - verticalSpeed / (2f * Mathf.Max(.01f, movement.JumpLaunchSpeed)));
            float pose = phase <= .5f ? Mathf.Lerp(0f, .575f, phase * 2f) :
                Mathf.Lerp(.575f, 1f, (phase - .5f) * 2f);
            animator.SetFloat(JumpPhase, grounded && !jumpPending ? 1f : pose);
        }
        if (jumpPending)
        {
            animator.CrossFadeInFixedTime(runningJump ? "RunningJump" : "Jump", 0.035f, 0);
            jumpPending = false;
        }
    }

    private void LateUpdate()
    {
        TrackUltimateGesture();
        if (PlayerPauseMenu.BlocksGameplay) return;
        if (health != null && health.IsDead) return;
        if (movement != null && movement.IsRolling) { RestoreStaffAttachment(); return; }
        var caster = GetComponent<PlayerSpellCaster>();
        bool attackInput = caster != null && (caster.BasicAction != null && caster.BasicAction.WasPressedThisFrame() ||
            caster.IceAction != null && caster.IceAction.WasPressedThisFrame());
        if (movement != null && movement.HasMovementInput || attackInput) StopTaunt();
        else if (Application.isFocused && Cursor.lockState == CursorLockMode.Locked && tauntAction != null && tauntAction.action.WasPressedThisFrame()) TryTaunt();
        if (taunting)
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName("Taunt") && state.normalizedTime >= 1f && !animator.IsInTransition(0)) StopTaunt();
            if (taunting) return;
        }
        AdvanceAnimation(Time.deltaTime);
        ApplyAuthoredStaffPose();
        ApplyStaffAttachment();
    }

    private void AdvanceAnimation(float deltaTime)
    {
        if (animator == null || animator.runtimeAnimatorController == null || deltaTime <= 0f) return;
        Vector3 velocity = controller.velocity;
        float speed = new Vector2(velocity.x, velocity.z).magnitude;
        bool grounded = controller.enabled && controller.isGrounded;
        float locomotionDampTime = movement != null && movement.IsSprinting ? 0.015f : 0.12f;
        animator.SetFloat(Speed, speed, locomotionDampTime, deltaTime);
        if (directionalController)
        {
            // Free locomotion turns toward travel. Do not blend through walking
            // strafes while that visual turn catches up with a sprint input.
            bool freeMovement = movement != null && !movement.UsesCombatLocomotion;
            float signedSpeed = freeMovement ? speed : strafeController ? Vector3.Dot(velocity, transform.forward) : Vector3.Dot(velocity, transform.forward) < -0.1f ? -speed : speed;
            animator.SetFloat(MoveSpeed, signedSpeed, locomotionDampTime, deltaTime);
            if (strafeController) animator.SetFloat(StrafeSpeed, freeMovement ? 0f : Vector3.Dot(velocity, transform.right), locomotionDampTime, deltaTime);
        }
        if (!extendedController) { animator.SetBool(Grounded, grounded); return; }
        UpdateCastLayer(deltaTime);
        if (damageLayer >= 0)
        {
            var hit = animator.GetCurrentAnimatorStateInfo(damageLayer);
            bool blending = animator.IsInTransition(damageLayer);
            var nextHit = blending ? animator.GetNextAnimatorStateInfo(damageLayer) : default;
            bool reacting = hit.IsName("DamageReaction") || nextHit.IsName("DamageReaction") || hit.IsName("ShieldImpact") || nextHit.IsName("ShieldImpact");
            if (reacting) damagePending = false;
            float weight = reacting || damagePending ? 1 : 0;
            if (blending && (hit.IsName("DamageReaction") || hit.IsName("ShieldImpact")) && nextHit.IsName("Empty"))
                weight = 1 - animator.GetAnimatorTransitionInfo(damageLayer).normalizedTime;
            animator.SetLayerWeight(damageLayer, Mathf.Clamp01(weight));
        }
        bool inactive = !controller.enabled || (movement != null && !movement.isActiveAndEnabled);
        bool active = inactive || !grounded || speed > 0.1f || jumpPending ||
            (movement != null && movement.HasMovementInput) || (caster != null && caster.IsCasting) || (shield != null && shield.IsCasting) || (skills != null && skills.IsBusy);
        if (active) ResetIdle();
        else idleSeconds += deltaTime;
        animator.SetBool(ExtendedIdle, idleSeconds >= extendedIdleDelay);
    }

    private void UpdateCastLayer(float deltaTime)
    {
        if (UpdateStaffStance(deltaTime)) return;
        if (UpdateCuratedGesture(deltaTime)) return;
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(1);
        if (rockAnimation && !rockThrowing && skills != null && skills.IsHoldingRock && skills.RockRiseProgress >= 1f && current.IsName("RockLift") && !animator.IsInTransition(1))
            animator.CrossFadeInFixedTime("RockHold", 0.12f, 1);
        if (rockAnimation && rockThrowing && !current.IsName("RockThrow") && !animator.IsInTransition(1)) rockAnimation = false;
        if (hasIcePlayback && caster != null && caster.IsIceCharging && !icePoseHeld &&
            current.IsName("IceCast") && current.normalizedTime >= 0.35f)
        {
            animator.Play("IceCast", 1, 0.35f);
            animator.SetFloat("IcePlayback", 0);
            icePoseHeld = true;
        }
        if (hasFirePlayback && (caster != null && (caster.IsCharging || caster.IsArcaneCharging) || skills != null && skills.IsHoldingRock) && !firePoseHeld &&
            current.IsName("FireCast") && current.normalizedTime >= 0.35f)
        {
            animator.Play("FireCast", 1, 0.35f);
            animator.SetFloat("FirePlayback", 0);
            firePoseHeld = true;
        }
        bool transitioning = animator.IsInTransition(1);
        AnimatorStateInfo next = transitioning ? animator.GetNextAnimatorStateInfo(1) : default;
        bool casting = IsCastState(current) || IsCastState(next);
        if (casting) castLayerPending = false;
        float weight = casting ? 1f : 0f;
        if (transitioning && IsCastState(current) && next.IsName("Empty"))
            weight = 1f - animator.GetAnimatorTransitionInfo(1).normalizedTime;
        else if (transitioning && current.IsName("Empty") && IsCastState(next))
            weight = animator.GetAnimatorTransitionInfo(1).normalizedTime;
        // An empty state with Write Defaults off retains its cached pose. Zero
        // layer weight returns the arms to the current locomotion pose cleanly.
        animator.SetLayerWeight(1, Mathf.Clamp01(weight));
    }

    private static bool IsCastState(AnimatorStateInfo state) => state.IsName("FireCast") || state.IsName("IceCast") ||
        state.IsName("ShieldCast") || state.IsName("WallCast") || state.IsName("RootsCast") ||
        state.IsName("RockLift") || state.IsName("RockHold") || state.IsName("RockThrow");

    private void OnRockThrow()
    {
        if (!hasRockAnimation || animator == null) return;
        rockThrowing = true;
        animator.SetLayerWeight(1, 1f);
        animator.CrossFadeInFixedTime("RockThrow", 0.08f, 1, 0f);
    }

    private void ResumeFire()
    {
        if (ReleaseStaffStance()) return;
        if (gesture == Gesture.Fire) PlayGesture("SpellFireShoot");
        else if (gesture == Gesture.Arcane) PlayGesture("SpellArcaneShoot");
        firePoseHeld = false;
        if (animator != null && hasFirePlayback) animator.SetFloat("FirePlayback", 1);
    }

    private void ResumeIce()
    {
        if (ReleaseStaffStance()) return;
        icePoseHeld = false;
        if (animator != null && hasIcePlayback) animator.SetFloat("IcePlayback", 1);
    }

    private void OnQuickCast(bool ice)
    {
        if (animator == null) return;
        if (AccelerateAuthoredStaffPreparation()) return;
        if (ice && hasIcePlayback) animator.SetFloat("IcePlayback", 2.2f);
        else if (!ice && hasFirePlayback) animator.SetFloat("FirePlayback", 2.2f);
    }
}


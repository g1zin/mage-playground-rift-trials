using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
[DisallowMultipleComponent]
public sealed partial class ThirdPersonPlayerController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform movementCamera;
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private InputActionReference jumpAction;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float movementSpeed = 6f;
    [SerializeField, Tooltip("Optional. Unassigned preserves the original single-speed movement.")]
    private InputActionReference sprintAction;
    [SerializeField, Min(0f)] private float runningSpeed = 6f;
    [SerializeField, Tooltip("While aiming or guarding, match the slower backward and sidestep clips without accelerating their cadence. Free movement uses full walk/run speed in every direction.")]
    private bool useDirectionalSpeedLimits;
    [SerializeField, Min(0.1f)] private float backwardSpeed = 1.05f;
    [SerializeField, Min(0.1f)] private float backwardRunningSpeed = 1.3f;
    [SerializeField, Min(0.1f)] private float strafeSpeed = 1.45f;
    [SerializeField, Min(0.1f)] private float strafeRunningSpeed = 1.8f;

    [Header("Jump and Gravity")]
    [SerializeField, Min(0f)] private float jumpHeight = 1.5f;
    [SerializeField, Tooltip("Downward acceleration in metres per second squared. More negative values make jumps quicker; values closer to zero make them floatier. Jump Height remains unchanged. Must be negative.")]
    private float gravity = -20f;
    [SerializeField, Tooltip("Small negative velocity that maintains contact with the ground.")]
    private float groundedVelocity = -2f;

    private CharacterController controller;
    private float verticalVelocity;
    [SerializeField, Min(1f)] private float facingSpeed = 540f;
    private ThirdPersonOrbitCamera orbitCamera;
    private PlayerSpellCaster spellCaster;
    private PlayerMagicShield magicShield;
    private PlayerStamina stamina;
    private float movementYaw;
    private bool wasMoving;

    public event System.Action<bool> JumpStarted;
    public bool HasMovementInput { get; private set; }
    public bool IsSprinting { get; private set; }
    public bool UsesCombatLocomotion { get; private set; }
    public bool IsAiming => spellCaster != null && spellCaster.IsAiming || magicShield != null && magicShield.IsRaised;
    public float VerticalVelocity => verticalVelocity;
    public float JumpLaunchSpeed => Mathf.Sqrt(-2f * gravity * jumpHeight);
    public float JumpFlightDuration => 2f * JumpLaunchSpeed / -gravity;
    public void ResetVerticalMotion() { verticalVelocity = groundedVelocity; }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        orbitCamera = movementCamera != null ? movementCamera.GetComponent<ThirdPersonOrbitCamera>() : null;
        spellCaster = GetComponent<PlayerSpellCaster>();
        magicShield = GetComponent<PlayerMagicShield>();
        stamina = GetComponent<PlayerStamina>();
        // Centre the imported visual on the capsule's yaw axis. The old lateral
        // prefab offset made the mage describe a circle whenever its root turned.
        var visual = GetComponentInChildren<Animator>();
        if (visual != null && visual.transform != transform)
        {
            var local = transform.InverseTransformPoint(visual.transform.position);
            visual.transform.position -= transform.TransformVector(new Vector3(local.x, 0f, local.z));
        }
        if (movementCamera == null || moveAction == null || moveAction.action == null ||
            jumpAction == null || jumpAction.action == null)
        {
            Debug.LogError("Assign a movement camera and Move/Jump input actions to the player.", this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        if (!PlayerPauseMenu.BlocksGameplay) FinishRoll();
        verticalVelocity = 0f;
        HasMovementInput = false;
        IsSprinting = false;
        UsesCombatLocomotion = false;
        wasMoving = false;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f || !controller.enabled || PlayerPauseMenu.BlocksGameplay)
            return;

        // The existing project-wide action asset owns action enable/disable lifetime.
        Vector2 input = Vector2.ClampMagnitude(moveAction.action.ReadValue<Vector2>(), 1f);
        HasMovementInput = input.sqrMagnitude > 0.0001f;
        Vector3 direction = MovementDirection(input);
        ReadRollInput(direction);
        if (IsRolling)
        {
            IsSprinting = UsesCombatLocomotion = false;
            stamina?.TrySprint(false, deltaTime);
            AdvanceRoll(deltaTime);
            return;
        }
        bool sprinting = HasMovementInput && sprintAction != null && sprintAction.action != null && sprintAction.action.IsPressed();
        if (stamina != null) sprinting = stamina.TrySprint(sprinting, deltaTime);
        IsSprinting = sprinting;

        // Sprint may leave the post-shot strafe grace period immediately. Keep the
        // camera's aim grace (IsAiming), and respect active casting and guarding.
        bool aiming = IsAiming && (!IsSprinting || spellCaster != null && spellCaster.IsActivelyAiming ||
            magicShield != null && magicShield.IsRaised);
        UsesCombatLocomotion = aiming;
        UpdateFacing(direction, aiming, deltaTime);

        if (controller.isGrounded && verticalVelocity <= 0f)
        {
            verticalVelocity = groundedVelocity;
            if (jumpAction.action.WasPressedThisFrame())
            {
                verticalVelocity = JumpLaunchSpeed;
                JumpStarted?.Invoke(sprinting && HasMovementInput);
            }
        }

        // Integrate displacement and velocity separately to preserve jump height across frame rates.
        float verticalDisplacement = verticalVelocity * deltaTime + 0.5f * gravity * deltaTime * deltaTime;
        verticalVelocity += gravity * deltaTime;
        float speed = sprinting ? runningSpeed : movementSpeed;
        if (useDirectionalSpeedLimits && aiming && HasMovementInput)
        {
            // Free movement turns the mage toward travel, so every input direction
            // uses the forward walk/run. Only combat keeps a separate facing direction.
            // An ellipse blends forward/backward and lateral limits smoothly on diagonals.
            // Keep the original input magnitude so analogue movement remains proportional.
            Vector2 heading = input.normalized;
            float longitudinal = heading.y < 0f ? (sprinting ? backwardRunningSpeed : backwardSpeed) : speed;
            float lateral = sprinting ? strafeRunningSpeed : strafeSpeed;
            if (longitudinal <= 0f) speed = 0f;
            else speed = 1f / Mathf.Sqrt(heading.x * heading.x / (lateral * lateral) +
                heading.y * heading.y / (longitudinal * longitudinal));
        }
        speed *= GetComponent<MageUltimateEffect>()?.MovementMultiplier ?? 1f;
        Vector3 displacement = direction * (speed * deltaTime);
        displacement.y = verticalDisplacement;
        CollisionFlags collisions = controller.Move(displacement);

        if ((collisions & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            verticalVelocity = 0f;
        if ((collisions & CollisionFlags.Below) != 0 && verticalVelocity < 0f)
            verticalVelocity = groundedVelocity;
    }

    private Vector3 MovementDirection(Vector2 input)
    {
        // Automatic recentering must not steer the movement it follows.
        bool moving = input.sqrMagnitude > .0001f;
        if (moving && (!wasMoving || orbitCamera == null || orbitCamera.HasLookInput))
            movementYaw = movementCamera.eulerAngles.y;
        wasMoving = moving;
        return Quaternion.Euler(0f, movementYaw, 0f) * new Vector3(input.x, 0f, input.y);
    }

    private void UpdateFacing(Vector3 direction, bool casting, float dt)
    {
        if (!casting && direction.sqrMagnitude < .0001f) return;
        Quaternion desired = casting ? Quaternion.Euler(0f, movementCamera.eulerAngles.y, 0f) :
            Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, facingSpeed * dt);
    }

    private void OnValidate()
    {
        gravity = Mathf.Min(gravity, -0.01f);
        groundedVelocity = Mathf.Min(groundedVelocity, -0.01f);
        movementSpeed = Mathf.Max(0f, movementSpeed);
        runningSpeed = Mathf.Max(0f, runningSpeed);
        backwardSpeed = Mathf.Max(0.1f, backwardSpeed);
        backwardRunningSpeed = Mathf.Max(0.1f, backwardRunningSpeed);
        strafeSpeed = Mathf.Max(0.1f, strafeSpeed);
        strafeRunningSpeed = Mathf.Max(0.1f, strafeRunningSpeed);
        jumpHeight = Mathf.Max(0f, jumpHeight);
    }
}

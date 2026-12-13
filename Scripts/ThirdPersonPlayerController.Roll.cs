using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class ThirdPersonPlayerController
{
    [Header("Dodge roll (opt-in)")]
    [SerializeField] private bool enableRolling;
    [SerializeField, Min(.2f)] private float rollDuration = .8f;
    [SerializeField, Min(0f)] private float rollDistance = 3.2f;
    [SerializeField, Min(0f)] private float rollRecovery = .2f;
    private float rollElapsed, rollReadyAt;
    private Vector3 rollDirection;
    private bool rollChordHeld, landingRollRequested;
    public bool IsRolling { get; private set; }
    public float RollDuration => rollDuration;
    public float RollProgress => IsRolling ? Mathf.Clamp01(rollElapsed / rollDuration) : 0;
    public bool HasDodgeProtection => IsRolling && !PlayerPauseMenu.BlocksGameplay && rollElapsed >= .08f && rollElapsed <= .42f;
    public event System.Action<bool> RollStarted;
    public event System.Action RollFinished;

    private void ReadRollInput(Vector3 direction)
    {
        if (!enableRolling) return;
        var keyboard = Keyboard.current;
        bool chord = Application.isFocused && keyboard != null &&
            (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed) && direction.sqrMagnitude > .001f;
        if (!chord) { rollChordHeld = landingRollRequested = false; return; }
        bool fresh = !rollChordHeld; rollChordHeld = true;
        if (IsRolling) return;
        if (controller.isGrounded && (fresh || landingRollRequested))
        {
            bool landing = landingRollRequested; landingRollRequested = false;
            TryStartRoll(direction, landing);
        }
        else if (fresh && !controller.isGrounded) landingRollRequested = true;
    }

    public bool TryRoll(Vector3 direction) => TryStartRoll(direction, false);
    private bool TryStartRoll(Vector3 direction, bool landing)
    {
        direction.y = 0;
        if (!enableRolling || !isActiveAndEnabled || controller == null || !controller.enabled || !controller.isGrounded ||
            IsRolling || Time.time < rollReadyAt || PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0 ||
            GetComponent<PlayerCombatHealth>()?.IsDead == true || direction.sqrMagnitude < .001f ||
            spellCaster != null && spellCaster.IsCasting || GetComponent<PlayerMageSkills>()?.IsBusy == true ||
            magicShield != null && (magicShield.IsCasting || magicShield.IsRaised) || GetComponent<MageUltimateEffect>()?.BlocksPlayerActions == true)
            return false;
        var driver = GetComponent<PlayerLocomotionAnimator>();
        if (driver == null || !driver.CanPlayRoll) return false;
        rollDirection = direction.normalized; rollElapsed = 0; IsRolling = true;
        IsSprinting = UsesCombatLocomotion = false; verticalVelocity = groundedVelocity;
        transform.rotation = Quaternion.LookRotation(rollDirection, Vector3.up);
        RollStarted?.Invoke(landing);
        return true;
    }

    private void AdvanceRoll(float seconds)
    {
        float previous = RollProgress;
        float advanced = rollElapsed + seconds;
        rollElapsed = advanced >= rollDuration - .00001f ? rollDuration : advanced;
        float next = RollProgress;
        // Integrate an ease-out distance curve, independent of frame rate.
        float distance = rollDistance * (Mathf.Sin(next * Mathf.PI * .5f) - Mathf.Sin(previous * Mathf.PI * .5f));
        float vertical = verticalVelocity * seconds + .5f * gravity * seconds * seconds;
        verticalVelocity += gravity * seconds;
        var displacement = rollDirection * distance; displacement.y = vertical;
        var collision = controller.Move(displacement);
        if ((collision & CollisionFlags.Below) != 0 && verticalVelocity < 0) verticalVelocity = groundedVelocity;
        if ((collision & CollisionFlags.Above) != 0 && verticalVelocity > 0) verticalVelocity = 0;
        if (rollElapsed >= rollDuration) FinishRoll();
    }
    private void FinishRoll()
    {
        if (!IsRolling) return;
        IsRolling = false; rollReadyAt = Time.time + rollRecovery;
        RollFinished?.Invoke();
    }
}

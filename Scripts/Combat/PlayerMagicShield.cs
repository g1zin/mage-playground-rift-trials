using UnityEngine;
using UnityEngine.InputSystem;

// A cast grants automatic protection. Input, aiming and arm poses never gate absorption.
[DefaultExecutionOrder(60)]
[DisallowMultipleComponent]
public sealed class PlayerMagicShield : MonoBehaviour
{
    public InputAction ShieldAction => PlayerSlotHotkeys.Resolve(gameObject, SkillProgressionDefinition.Shield, shieldAction?.action);
    PlayerSkillProgression progression;
    public bool IsUnlocked => progression == null || progression.Rank(SkillProgressionDefinition.Shield) > 0;
    [SerializeField] InputActionReference shieldAction;
    [SerializeField, Min(0f)] float cooldown = 120f;
    [SerializeField, Min(0f)] float castDuration = 1f;
    [SerializeField, Min(1)] int maximumHits = 3;
    float readyAt, releaseAt, pulseUntil, activatedAt;
    bool casting;
    int hits;
    PlayerCombatHealth health;
    PlayerSpellCaster attacks;
    PlayerMageSkills skills;
    MageUltimateEffect ultimate;
    CharacterController capsule;
    public bool IsCasting => casting;
    public bool IsActive => isActiveAndEnabled && hits > 0 && health != null && !health.IsDead;
    // Existing movement/cast consumers can still query this: the barrier never raises a guard.
    public bool IsRaised => false;
    public int RemainingHits => hits;
    public int MaximumHits => Mathf.Max(1, progression == null ? maximumHits : progression.Stats(SkillProgressionDefinition.Shield)?.protectionHits ?? 1);
    public float CooldownDuration => cooldown * (progression?.Stats(SkillProgressionDefinition.Shield)?.cooldownMultiplier ?? 1);
    public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);
    public Vector3 ShieldPosition => capsule != null ? transform.TransformPoint(capsule.center) : transform.position;
    public Vector3 BarrierSize
    {
        get
        {
            float width = capsule != null ? Mathf.Max(1.5f, capsule.radius * 2 + .7f) : 1.5f;
            return new Vector3(width, capsule != null ? capsule.height + .3f : 2.2f, width);
        }
    }
    public float ImpactPulse => Mathf.Clamp01((pulseUntil - Time.time) / .22f);
    public float Appearance => Mathf.SmoothStep(.82f, 1f, Mathf.Clamp01((Time.time - activatedAt) / .25f));
    public event System.Action CastStarted;
    public event System.Action Absorbed;

    void Awake()
    {
        progression = GetComponent<PlayerSkillProgression>(); health = GetComponent<PlayerCombatHealth>();
        attacks = GetComponent<PlayerSpellCaster>(); skills = GetComponent<PlayerMageSkills>();
        ultimate = GetComponent<MageUltimateEffect>(); capsule = GetComponent<CharacterController>();
        var visual = ApprovedMagicVisual.Create("MagicShield", transform);
        if (visual != null) { visual.transform.SetParent(transform, false); visual.BindShield(this); }
    }
    public bool TryCast()
    {
        if (GetComponent<ThirdPersonPlayerController>()?.IsRolling == true) return false;
        if (!IsUnlocked || !PlayerAbilityLoadout.Allows(gameObject, SkillProgressionDefinition.Shield) || PlayerPauseMenu.BlocksGameplay || !isActiveAndEnabled || health == null || health.IsDead ||
            casting || IsActive || (attacks != null && attacks.IsCasting) || ultimate != null && ultimate.BlocksPlayerActions ||
            skills != null && skills.IsBusy || Time.time < readyAt) return false;
        casting = true; releaseAt = Time.time + castDuration; readyAt = Time.time + CooldownDuration;
        CastStarted?.Invoke(); return true;
    }
    void Update()
    {
        if (health == null || health.IsDead) { Clear(); return; }
        if (PlayerPauseMenu.BlocksGameplay) return;
        if (Application.isFocused && Time.deltaTime > 0f && Cursor.lockState == CursorLockMode.Locked &&
            ShieldAction != null && ShieldAction.WasPressedThisFrame()) TryCast();
        if (casting && Time.time >= releaseAt) { casting = false; hits = MaximumHits; activatedAt = Time.time; }
    }
    public bool TryAbsorbHit(Vector3 impactPoint)
    {
        if (!IsActive || casting || PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0) return false;
        hits--; pulseUntil = Time.time + .22f;
        Absorbed?.Invoke();
        MageAudio.Play(hits==0?MageSound.ShieldBreak:MageSound.ShieldBlock, impactPoint, MageAudioLane.Feedback);
        CombatBurst.Spawn(impactPoint, new Color(.3f, .85f, 1f), hits == 0 ? .8f : .35f, .2f, hits == 0 ? 8 : 4);
        return true;
    }
    public void Dismiss() => Clear();
    internal void RestoreRun(int remainingHits, float cooldownRemaining)
    {
        Clear(); hits = remainingHits; readyAt = Time.time + cooldownRemaining; activatedAt = Time.time;
    }
    void Clear() { casting = false; hits = 0; pulseUntil = 0; }
    void OnDisable() => Clear();
}

using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public sealed class EnemyHealth : MonoBehaviour, IProjectileHitReceiver, IFireDamageReceiver
{
    [SerializeField, Min(1)] private int hitsRequired = 4;
    [SerializeField] private bool boss;
    [SerializeField] private string bossDisplayName = "MINE LORD";
    [SerializeField] private TextMesh hitLabel;
    [SerializeField] private Renderer[] bodyRenderers;
    private float remainingHits;
    private float burnRemaining, burnRate;
    public float Health => remainingHits;
    public int MaximumHealth => hitsRequired;
    public bool IsBoss => boss;
    public string DisplayName => boss ? bossDisplayName : name;
    public bool IsBurning => burnRemaining > 0f;
    private bool dead;
    private float flashUntil;
    private Camera viewingCamera;
    private MaterialPropertyBlock properties;
    public int RemainingHits => Mathf.CeilToInt(remainingHits);
    public bool IsDead => dead;
    public event System.Action<Transform> Attacked;
    public event System.Action<EnemyHealth> Died;
    public event System.Action<EnemyHealth, float> DamageApplied;
    public Vector3 DamagePoint => transform.TransformPoint(Vector3.up * 0.6f);
    public void AlertToAttack(Transform source) { if (!dead && source != null) Attacked?.Invoke(source); }

    private void Awake()
    {
        remainingHits = Mathf.Max(1, hitsRequired);
        properties = new MaterialPropertyBlock();
        UpdateLabel();
        // Keep health data and the boss HUD; omit prototype world-space numbers.
        if (MageVfxResources.IsGameplay(gameObject.scene) && hitLabel != null &&
            hitLabel.TryGetComponent<Renderer>(out var labelRenderer)) labelRenderer.enabled = false;
    }

    private void Start()
    {
        if (MageVfxResources.IsGameplay(gameObject.scene) && GetComponent<CombatEnemyBrain>() != null && GetComponent<EnemyOutline>() == null)
            gameObject.AddComponent<EnemyOutline>();
        EnemyCombatReadability.Register(this);
    }

    internal void ConfigureArenaHealth(float multiplier)
    {
        if(float.IsNaN(multiplier)||float.IsInfinity(multiplier))multiplier=1;
        hitsRequired = (int)System.Math.Max(1,System.Math.Min(1000000,System.Math.Round(hitsRequired*(double)Mathf.Clamp(multiplier,1,1000))));
        remainingHits = hitsRequired; UpdateLabel();
    }

    public void ReceiveProjectileHit()
    { ReceiveFireDamage(new FireDamage(1f)); }

    public void ReceiveFireDamage(FireDamage damage)
    {
        if (dead || !isActiveAndEnabled) return;
        // A shield blocks damage, not awareness of the incoming attacker.
        if (damage.Source != null && (damage.Amount > 0f || (damage.BurnPerSecond > 0f && damage.BurnDuration > 0f)))
            Attacked?.Invoke(damage.Source);
        EnemyShield shield = GetComponent<EnemyShield>();
        if (shield != null && shield.Absorb()) return;
        ApplyDamage(damage.Amount);
        if (!dead && damage.BurnPerSecond > 0f && damage.BurnDuration > 0f)
        { burnRate = damage.BurnPerSecond; burnRemaining = damage.BurnDuration; }
    }

    private void ApplyDamage(float amount)
    {
        if (amount <= 0f) return;
        float before = remainingHits;
        remainingHits = Mathf.Max(0, remainingHits - Mathf.Max(0f, amount));
        float applied = before - remainingHits;
        if (applied > 0) DamageApplied?.Invoke(this, applied);
        if(remainingHits>0 && amount>=.2f)MageAudio.Play(MageSound.EnemyHurt,DamagePoint);
        var flash = GetComponent<DamageFlash>();
        if (flash == null) flash = gameObject.AddComponent<DamageFlash>();
        flash.Flash(bodyRenderers != null && bodyRenderers.Length > 0 ? bodyRenderers : null);
        flashUntil = Time.time + 0.14f;
        UpdateLabel();
        if (remainingHits == 0) Kill();
    }

    public void ReceiveIceDamage(float amount, Transform source)
    { ReceiveArcaneDamage(amount, source); }

    public void ReceiveArcaneDamage(float amount, Transform source)
    {
        if (dead || !isActiveAndEnabled || amount <= 0f) return;
        if (source != null) Attacked?.Invoke(source);
        EnemyShield shield = GetComponent<EnemyShield>();
        if (shield != null && shield.Absorb()) return;
        ApplyDamage(amount);
    }

    private void Update()
    {
        if (dead || burnRemaining <= 0f) return;
        EnemyShield shield = GetComponent<EnemyShield>();
        if (shield != null && shield.IsActive) { burnRemaining = 0f; return; }
        float step = Mathf.Min(Time.deltaTime, burnRemaining);
        burnRemaining -= step;
        if (burnRemaining < 0.00001f) burnRemaining = 0f;
        ApplyDamage(burnRate * step);
    }

    public void ReceiveExplosion(Vector3? origin = null)
    {
        if (dead || !isActiveAndEnabled) return;
        GetComponent<CombatEnemyBrain>()?.AlertToExplosion(origin ?? DamagePoint);
        EnemyShield shield = GetComponent<EnemyShield>();
        if (shield != null && shield.Absorb(true)) { burnRemaining = 0f; return; }
        float applied = remainingHits;
        remainingHits = 0;
        if (applied > 0) DamageApplied?.Invoke(this, applied);
        Kill();
    }

    public void Kill()
    {
        if (dead || !isActiveAndEnabled) return;
        dead = true;
        MageAudio.Play(boss?MageSound.BossDeath:GetComponent<CombatEnemyBrain>()?.IsGroundEnemy==false?MageSound.FlyingDeath:MageSound.EnemyDeath, DamagePoint);
        remainingHits = 0;
        foreach (var inventory in FindObjectsByType<PlayerPotionInventory>(FindObjectsSortMode.None))
            if (inventory.gameObject.scene == gameObject.scene) { inventory.DropFrom(this); break; }
        foreach (Collider shape in GetComponentsInChildren<Collider>()) shape.enabled = false;
        NavMeshAgent agent = GetComponent<NavMeshAgent>();
        if (agent != null) agent.enabled = false;
        CombatBurst.Spawn(DamagePoint, new Color(1f, 0.06f, 0.02f), 1.1f, 0.35f, 7);
        Died?.Invoke(this);
        GetComponentInChildren<EnemyModelAnimator>()?.PlayDeath();
        Destroy(gameObject);
    }

    private void LateUpdate()
    {
        if (viewingCamera == null) viewingCamera = Camera.main;
        if (hitLabel != null && viewingCamera != null) hitLabel.transform.rotation = viewingCamera.transform.rotation;
        properties.SetColor("_EmissionColor", IsBurning ? new Color(1f, 0.2f, 0.01f) * (1.5f + Mathf.Sin(Time.time * 12f) * 0.5f) : Time.time < flashUntil ? new Color(1f, 0.035f, 0.02f) * 2f : Color.black);
        if (bodyRenderers != null)
            foreach (Renderer body in bodyRenderers)
                if (body != null) body.SetPropertyBlock(properties);
    }

    private void UpdateLabel()
    {
        if (hitLabel != null) hitLabel.text = (boss ? bossDisplayName + "  " : "") + remainingHits.ToString("0.##") + " HP";
    }

    private void OnValidate() { hitsRequired = Mathf.Max(1, hitsRequired); }
}

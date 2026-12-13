using UnityEngine;

[RequireComponent(typeof(EnemyHealth))]
[DisallowMultipleComponent]
public sealed class EnemyControlStatus : MonoBehaviour
{
    private EnemyHealth health;
    private CombatEnemyBrain brain;
    private float rootUntil, staggerUntil;
    private float freezeUntil;
    private float nextUltimatePush;
    private float slowUntil,slowMultiplier=1;

    // Frequent hits interrupt continuously, but displacement is throttled to avoid launching targets.
    public void ApplyUltimateImpact(Transform source, Vector3 direction, float push = 0.65f, float stun = 0.3f)
    {
        if (health.IsBoss || health.IsDead || GetComponent<EnemyShield>()?.IsActive == true) return;
        ApplyStagger(stun, source);
        if (Time.time < nextUltimatePush) return;
        nextUltimatePush = Time.time + 0.6f;
        direction = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
        brain?.TryDisplace(direction * push);
    }
    public bool IsFrozen => Time.time < freezeUntil;
    public float FreezeRemaining => Mathf.Max(0, freezeUntil - Time.time);
    public bool IsRooted => Time.time < rootUntil;
    public bool IsStaggered => Time.time < staggerUntil;
    public float MovementMultiplier => IsFrozen || IsStaggered ? 0 : Mathf.Min(IsRooted ? (health.IsBoss ? 0.55f : 0) : 1,Time.time<slowUntil?slowMultiplier:1);
    public void ApplySlow(float multiplier,float duration,Transform source)
    {
        if(!isActiveAndEnabled||health.IsDead||GetComponent<EnemyShield>()?.IsActive==true)return;
        slowMultiplier=Mathf.Clamp(multiplier,health.IsBoss ? .7f : .1f,1);slowUntil=Time.time+Mathf.Max(0,duration);health.AlertToAttack(source);
    }

    public bool ApplyFreeze(float duration, Transform source)
    {
        if (!isActiveAndEnabled || health.IsDead || GetComponent<EnemyShield>()?.IsActive == true) return false;
        freezeUntil = Mathf.Max(freezeUntil, Time.time + duration);
        var frost = GetComponent<EnemyFreezeVisual>();
        if (frost == null) frost = gameObject.AddComponent<EnemyFreezeVisual>();
        frost.Show(this);
        brain?.InterruptAttack();
        health.AlertToAttack(source);
        return true;
    }

    private void Awake() { health = GetComponent<EnemyHealth>(); brain = GetComponent<CombatEnemyBrain>(); }

    public bool ApplyRoot(float duration, Transform source)
    {
        if (!isActiveAndEnabled || health.IsDead || brain == null || !brain.IsGroundEnemy) return false;
        rootUntil = Mathf.Max(rootUntil, Time.time + duration);
        health.AlertToAttack(source);
        return true;
    }

    public void ApplyStagger(float duration, Transform source, bool applyBossResistance = true)
    {
        if (!isActiveAndEnabled || health.IsDead) return;
        staggerUntil = Mathf.Max(staggerUntil, Time.time + (health.IsBoss && applyBossResistance ? duration * 0.3f : duration));
        brain?.InterruptAttack();
        var dizzy = GetComponent<EnemyStunVisual>() ?? gameObject.AddComponent<EnemyStunVisual>();
        dizzy.Show(this);
        health.AlertToAttack(source);
    }

    private void OnDisable() { rootUntil = staggerUntil = freezeUntil = nextUltimatePush = slowUntil = 0; slowMultiplier=1; }
}

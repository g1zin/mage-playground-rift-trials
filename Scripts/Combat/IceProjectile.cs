using UnityEngine;

[DisallowMultipleComponent]
public sealed class IceProjectile : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float speed = 18f;
    [SerializeField, Min(0.01f)] private float radius = 0.28f;
    [SerializeField, Min(0.1f)] private float maximumDistance = 30f;
    [SerializeField, Min(0f)] private float damage = 2f;
    [SerializeField] private LayerMask collisionLayers = ~0;
    [SerializeField] private TrailRenderer trail;
    private Transform owner;
    private float travelled;
    private bool launched;
    private IceVolley volley;
    private bool reusable;
    private FrostUltimateStream ultimateStream;
    private Collider[] overlaps = new Collider[16];
    private RaycastHit[] sweepHits = new RaycastHit[16];
    public void LaunchReusable(Transform caster, float amount, FrostUltimateStream stream = null)
    {
        ultimateStream = stream; reusable = true; owner = caster; damage = amount; volley = null;
        travelled = 0; launched = true;
        speed = 24f;
        ApprovedMagicVisual.Attach("IceSpike", transform);
        if (trail != null) { trail.Clear(); trail.emitting = true; }
    }
    public float Radius => radius;
    public LayerMask CollisionLayers => collisionLayers;
    public float Travelled => travelled;
    public float MaximumRange => maximumDistance;

    public void Launch(Transform caster, IceVolley chargedVolley = null, float damageMultiplier = 1)
    {
        damage *= damageMultiplier;
        owner = caster;
        volley = chargedVolley;
        launched = true;
        ApprovedMagicVisual.Attach("IceSpike", transform);
        if (trail != null) trail.Clear();
    }

    private void Update()
    {
        if (!launched || Time.deltaTime <= 0f) return;
        float distance = Mathf.Min(speed * Time.deltaTime, Mathf.Max(0f, maximumDistance - travelled));
        if (distance <= 0f) { Expire(); return; }
        float size = reusable ? 0.65f : 1f;
        Vector3 rear = transform.position - transform.forward * (0.42f * size);
        Vector3 tip = transform.position + transform.forward * (0.82f * size);
        int count;
        while ((count = Physics.OverlapCapsuleNonAlloc(rear, tip, radius * size, overlaps, collisionLayers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
            System.Array.Resize(ref overlaps, overlaps.Length * 2);
        for (int i = 0; i < count; i++)
            if (FireProjectile.IsSolidTarget(overlaps[i], owner)) { MagePlaygroundEncounterBindings.AlertProjectilePass(transform.position, transform.position, radius, owner); Impact(overlaps[i]); return; }
        float nearest = float.PositiveInfinity;
        Collider target = null;
        while ((count = Physics.CapsuleCastNonAlloc(rear, tip, radius * size, transform.forward, sweepHits, distance,
            collisionLayers, QueryTriggerInteraction.Ignore)) == sweepHits.Length)
            System.Array.Resize(ref sweepHits, sweepHits.Length * 2);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = sweepHits[i];
            if (FireProjectile.IsSolidTarget(hit.collider, owner) && hit.distance < nearest)
            { nearest = hit.distance; target = hit.collider; }
        }
        MagePlaygroundEncounterBindings.AlertProjectilePass(transform.position,
            transform.position + transform.forward * (target != null ? nearest : distance), radius, owner);
        if (target != null)
        {
            transform.position += transform.forward * nearest;
            travelled += nearest;
            Impact(target);
            return;
        }
        transform.position += transform.forward * distance;
        travelled += distance;
        if (travelled >= maximumDistance) Expire();
    }

    private void Impact(Collider target)
    {
        target.GetComponentInParent<TrainingPracticeTarget>()?.ReceiveIceDamage(damage);
        // Ice damages enemies without applying burn or igniting explosive barrels.
        EnemyHealth enemy = target.GetComponentInParent<EnemyHealth>();
        if (enemy != null && !enemy.IsDead)
            PlayerCombatFeedback.Report(owner, enemy.GetComponent<EnemyShield>()?.IsActive == true ? CombatFeedbackKind.Shield : CombatFeedbackKind.Hit);
        bool shielded = enemy != null && enemy.GetComponent<EnemyShield>()?.IsActive == true;
        MageAudio.Play(shielded ? MageSound.ShieldBlock : MageSound.IceImpact, transform.position);
        ApprovedMagicVisual.Impact("IceSpike", transform, transform.position, reusable ? .5f : 1);
        if (enemy != null) { volley?.Hit(enemy, owner); enemy.ReceiveIceDamage(damage, owner); }
        if (reusable && ultimateStream != null) ultimateStream.RegisterHit(shielded ? null : enemy);
        ultimateStream = null;
        CombatBurst.Spawn(transform.position, new Color(0.25f, 0.85f, 1f), reusable ? 0.35f : 0.65f, 0.25f, reusable ? 3 : 8, !reusable);
        Expire();
    }

    private void Expire()
    {
        if (launched && reusable && ultimateStream != null) ultimateStream.RegisterMiss();
        ultimateStream = null;
        launched = false;
        if (reusable)
        {
            if (trail != null) { trail.emitting = false; trail.Clear(); }
            gameObject.SetActive(false);
            return;
        }
        if (trail != null)
        {
            trail.emitting = false;
            trail.transform.SetParent(null, true);
            Destroy(trail.gameObject, trail.time);
        }
        Destroy(gameObject);
    }
}

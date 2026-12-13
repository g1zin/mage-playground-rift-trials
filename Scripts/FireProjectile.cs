using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FireProjectile : MonoBehaviour
{
    [Header("Flight")]
    [SerializeField, Min(0.01f)] private float speed = 12f;
    [SerializeField, Min(0.01f)] private float radius = 0.2f;
    [SerializeField] private LayerMask collisionLayers = ~0;
    [SerializeField] private TrailRenderer trail;
    [Header("Combat fire (opt in)")]
    [SerializeField] private bool combatFire;
    [SerializeField] private float fullDamageDistance = 5f;
    [SerializeField] private float halfDamageDistance = 20f;
    [SerializeField] private float maximumDistance = 25f;
    private float travelled;
    private Vector3 initialScale;
    private float initialTrailWidth;
    private float chargeFraction;
    private float rankDamage = 1;
    // Approved RC2 full-charge blast. Sweep radius and normal fire remain independent.
    public const float ChargedExplosionRadius = 2f;
    private Collider[] blastOverlaps;
    private HashSet<MonoBehaviour> blastRecipients;
    private System.Collections.Generic.List<MonoBehaviour> blastTargets;
    private MonoBehaviour blastFallback;
    private bool impactResolved, hasContact;
    private Vector3 contactPoint, contactNormal;
    private float DistanceMultiplier => combatFire ? Mathf.Lerp(1f, 0.5f,
        Mathf.InverseLerp(fullDamageDistance, halfDamageDistance, travelled)) : 1f;
    public float DamageMultiplier => rankDamage * DistanceMultiplier * Mathf.Lerp(1f, 2f, chargeFraction);
    public bool IsFullyCharged => chargeFraction >= 1f;
    public float ChargeFraction => chargeFraction;
    public float Travelled => travelled;
    public float MaximumRange => combatFire ? maximumDistance : float.PositiveInfinity;

    private Transform owner;
    private bool launched;

    public float Radius => radius * Mathf.Lerp(1f, 2f, chargeFraction);
    public LayerMask CollisionLayers => collisionLayers;

    public void Launch(Transform caster, float charge = 0f, float damageMultiplier = 1)
    {
        rankDamage = damageMultiplier;
        owner = caster;
        launched = true;
        impactResolved = false; hasContact = false;
        chargeFraction = Mathf.Clamp01(charge);
        initialScale = transform.localScale * Mathf.Lerp(1f, 2f, chargeFraction);
        transform.localScale = initialScale;
        if (trail != null) { initialTrailWidth = trail.widthMultiplier * Mathf.Lerp(1f, 2f, chargeFraction); trail.widthMultiplier = initialTrailWidth; }
        if (trail != null) trail.Clear();
        var body = GetComponent<MeshRenderer>();
        if (body != null) body.enabled = false;
        if (ApprovedMagicVisual.Attach("Fireball", transform, 2) == null)
        {
        var visual = new GameObject("Flying fire core and embers");
        visual.transform.SetParent(transform, false);
        visual.AddComponent<FireChargeVisual>().InitializeProjectile(this);
        }
    }

    public static bool IsSolidTarget(Collider candidate, Transform caster)
    {
        return candidate != null && (caster == null || !candidate.transform.IsChildOf(caster)) &&
            candidate.GetComponentInParent<FireProjectile>() == null && candidate.GetComponentInParent<IceProjectile>() == null && candidate.GetComponentInParent<ArcaneProjectile>() == null;
    }

    private void Update()
    {
        if (!launched) return;

        // Sweep the complete travelled distance, including at low frame rates.
        float distance = speed * Time.deltaTime;
        if (combatFire) distance = Mathf.Min(distance, Mathf.Max(0f, maximumDistance - travelled));
        if (combatFire && distance <= 0f) { Expire(); return; }
        float currentRadius = Radius * DistanceMultiplier;
        if (distance <= 0f) return;
        foreach (Collider hit in Physics.OverlapSphere(transform.position, currentRadius,
            collisionLayers, QueryTriggerInteraction.Ignore))
        {
            if (IsSolidTarget(hit, owner))
            {
                MagePlaygroundEncounterBindings.AlertProjectilePass(transform.position, transform.position, currentRadius, owner);
                if (IsFullyCharged) { CombatPhysics.ImpactContact(hit,transform.position,transform.forward,out contactPoint,out contactNormal); hasContact = true; }
                FinishImpact(hit);
                return;
            }
        }

        float nearest = float.PositiveInfinity;
        Collider impactedCollider = null;
        RaycastHit contact = default;
        foreach (RaycastHit hit in Physics.SphereCastAll(transform.position, currentRadius,
            transform.forward, distance, collisionLayers, QueryTriggerInteraction.Ignore))
            if (IsSolidTarget(hit.collider, owner) && hit.distance < nearest)
            {
                nearest = hit.distance;
                impactedCollider = hit.collider;
                contact = hit;
            }

        MagePlaygroundEncounterBindings.AlertProjectilePass(transform.position,
            transform.position + transform.forward * (float.IsPositiveInfinity(nearest) ? distance : nearest), currentRadius, owner);
        if (!float.IsPositiveInfinity(nearest))
        {
            transform.position += transform.forward * nearest;
            travelled += nearest;
            contactPoint = contact.point; contactNormal = contact.normal; hasContact = true;
            FinishImpact(impactedCollider);
            return;
        }

        transform.position += transform.forward * distance;
        travelled += distance;
        if (combatFire)
        {
            transform.localScale = initialScale * DistanceMultiplier;
            if (trail != null) trail.widthMultiplier = initialTrailWidth * DistanceMultiplier;
            if (travelled >= maximumDistance) Expire();
        }
    }

    private void FinishImpact(Collider impactedCollider)
    {
        if (impactResolved || impactedCollider == null) return;
        impactResolved = true;
        launched = false;
        if (IsFullyCharged) { FinishChargedImpact(impactedCollider); return; }
        ApprovedMagicVisual.Impact("FireballImpact", transform, transform.position, Mathf.Lerp(1, 1.8f, chargeFraction));
        var enemy = impactedCollider.GetComponentInParent<EnemyHealth>();
        bool shielded = enemy != null && enemy.GetComponent<EnemyShield>()?.IsActive == true;
        MageAudio.Play(shielded ? MageSound.ShieldBlock : MageSound.FireImpact, transform.position);
        if (enemy != null && !enemy.IsDead)
            PlayerCombatFeedback.Report(owner, shielded ? CombatFeedbackKind.Shield : CombatFeedbackKind.Hit);
        CombatBurst.Spawn(transform.position, shielded ? new Color(0.4f, 0.65f, 1f) : new Color(1f, 0.45f, 0.08f), 0.4f, 0.18f, 3);
        foreach (MonoBehaviour component in impactedCollider.GetComponentsInParent<MonoBehaviour>())
            if (component.isActiveAndEnabled && component is IFireDamageReceiver receiver)
            {
                receiver.ReceiveFireDamage(new FireDamage(DamageMultiplier,
                    combatFire ? 0.25f * DamageMultiplier : 0f, combatFire ? 2f : 0f, owner));
                Expire();
                return;
            }
        foreach (MonoBehaviour component in impactedCollider.GetComponentsInParent<MonoBehaviour>())
        {
            if (component.isActiveAndEnabled && component is IProjectileHitReceiver receiver)
            {
                receiver.ReceiveProjectileHit();
                break;
            }
        }
        Expire();
    }

    private void FinishChargedImpact(Collider direct)
    {
        if (!hasContact) CombatPhysics.ImpactContact(direct,transform.position,transform.forward,out contactPoint,out contactNormal);
        Vector3 point = contactPoint;
        Vector3 normal = contactNormal;
        if (normal.sqrMagnitude < .0001f) normal = Vector3.up;
        Vector3 visibilityOrigin = point + normal.normalized * .035f;
        var enemy = direct.GetComponentInParent<EnemyHealth>();
        bool shielded = enemy != null && enemy.GetComponent<EnemyShield>()?.IsActive == true;
        var damage = new FireDamage(DamageMultiplier, combatFire ? .25f * DamageMultiplier : 0f, combatFire ? 2f : 0f, owner);
        ApprovedMagicVisual.Impact("FireballImpact",transform,point,1.8f);
        CombatBurst.Spawn(point,new Color(1f,.32f,.035f),ChargedExplosionRadius,.55f,10);
        MageAudio.Play(shielded ? MageSound.ShieldBlock : MageSound.FireImpact,point);
        if (blastOverlaps == null) blastOverlaps = new Collider[32];
        if (blastRecipients == null) blastRecipients = new HashSet<MonoBehaviour>();
        if (blastTargets == null) blastTargets = new System.Collections.Generic.List<MonoBehaviour>(8);
        blastRecipients.Clear(); blastTargets.Clear(); blastFallback = null;
        // Include the contacted recipient explicitly, even when PhysX has not synchronized
        // a freshly spawned collider yet. The set also includes every splash recipient.
        ReceiveCharged(direct,damage,visibilityOrigin,true);
        int count = SkillPhysics.Overlap(point,ChargedExplosionRadius,ref blastOverlaps);
        for (int i=0;i<count;i++) ReceiveCharged(blastOverlaps[i],damage,visibilityOrigin,false);
        // Confirm contact before lethal damage destroys the original recipient,
        // matching the normal projectile's existing feedback ordering.
        if (enemy != null && !enemy.IsDead)
            PlayerCombatFeedback.Report(owner,shielded ? CombatFeedbackKind.Shield : CombatFeedbackKind.ChargedHit);
        // Snapshot visibility before a destructible direct recipient can disappear.
        foreach (var target in blastTargets)
            if (target != null && target.isActiveAndEnabled && target is IFireDamageReceiver receiver) receiver.ReceiveFireDamage(damage);
        if (blastFallback != null && blastFallback.isActiveAndEnabled && blastFallback is IProjectileHitReceiver fallback) fallback.ReceiveProjectileHit();
        Expire();
    }

    private void ReceiveCharged(Collider shape,FireDamage damage,Vector3 visibilityOrigin,bool direct)
    {
        if (shape == null || owner != null && shape.transform.IsChildOf(owner)) return;
        var enemy = shape.GetComponentInParent<EnemyHealth>();
        var practice = shape.GetComponentInParent<TrainingPracticeTarget>();
        // Splash follows the same actor eligibility as the existing spell area paths.
        if (!direct && enemy == null && practice == null) return;
        if (enemy != null && enemy.IsDead) return;
        foreach (var component in shape.GetComponentsInParent<MonoBehaviour>())
        {
            if (!component.isActiveAndEnabled || component is not IFireDamageReceiver receiver) continue;
            if (!blastRecipients.Add(component)) return;
            Vector3 point = enemy != null ? enemy.DamagePoint : component.transform.position + Vector3.up * .6f;
            if (!direct && !CombatPhysics.Visible(visibilityOrigin,point,owner,component.transform)) return;
            blastTargets.Add(component); return;
        }
        if (direct) foreach (var component in shape.GetComponentsInParent<MonoBehaviour>())
            if (component.isActiveAndEnabled && component is IProjectileHitReceiver receiver)
            { blastFallback = component; break; }
    }

    private void Expire()
    {
        launched = false;
        // The detached trail is cosmetic and cannot deal damage.
        if (trail != null)
        {
            trail.emitting = false;
            trail.transform.SetParent(null, true);
            Destroy(trail.gameObject, trail.time);
        }
        Destroy(gameObject);
    }

    private void OnValidate()
    {
        speed = Mathf.Max(0.01f, speed);
        radius = Mathf.Max(0.01f, radius);
    }
}

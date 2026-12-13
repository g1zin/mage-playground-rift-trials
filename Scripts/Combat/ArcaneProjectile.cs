using UnityEngine;

// Uses the same collision, health, shield and awareness contracts as the other bolts.
public sealed class ArcaneProjectile : MonoBehaviour
{
    [SerializeField] private float speed = 24, maximumRange = 30, radius = 0.16f, damage = 1.25f;
    [SerializeField] private float turnDegreesPerSecond = 540;
    private Transform owner;
    private EnemyHealth target;
    private float travelled, damageMultiplier = 1;
    private bool launched;
    private float age, scatterDuration, scatterPhase;
    private Vector3 scatterDirection, guidancePoint;
    private PlayerSpellCaster guide;
    private RaycastHit[] hits = new RaycastHit[32];
    private Collider[] overlaps = new Collider[16];
    public float Radius => radius;
    public void Launch(Transform source, EnemyHealth trackingTarget, SkillProgressionDefinition.Rank rank)
        => Launch(source, trackingTarget, rank, transform.position + transform.forward * maximumRange, 0);

    public void Launch(Transform source, EnemyHealth trackingTarget, SkillProgressionDefinition.Rank rank, Vector3 aimPoint, int volleyIndex)
    {
        owner = source; target = trackingTarget; launched = true;
        ApprovedMagicVisual.Attach("ArcaneBolt", transform, 2.4f);
        guide = source != null ? source.GetComponent<PlayerSpellCaster>() : null;
        guidancePoint = aimPoint; age = travelled = 0;
        scatterDuration = 0.8f + Mathf.Clamp(volleyIndex, 0, 2) * 0.08f;
        scatterPhase = Random.Range(0f, Mathf.PI * 2);
        float side = volleyIndex == 1 ? -1 : volleyIndex == 2 ? 1 : Random.value < 0.5f ? -1 : 1;
        scatterDirection = (Quaternion.AngleAxis(side * Random.Range(40f, 70f), Vector3.up) * transform.forward + Vector3.up * Random.Range(0.15f, 0.4f)).normalized;
        transform.rotation = Quaternion.LookRotation(scatterDirection);
        if (rank != null) { damageMultiplier = rank.damageMultiplier; speed *= rank.projectileSpeedMultiplier; maximumRange *= rank.rangeMultiplier; }
    }
    private void Update()
    {
        if (PlayerPauseMenu.BlocksGameplay) return;
        AdvanceFlight(Time.deltaTime);
    }
    private void AdvanceFlight(float deltaTime)
    {
        if (!launched || deltaTime <= 0) return;
        if (owner == null || age >= 8f) { launched = false; Destroy(gameObject); return; }
        age += deltaTime;
        float flightSpeed;
        if (age < scatterDuration)
        {
            // Each bolt drifts in a different direction before acquiring guidance.
            Vector3 direction = Quaternion.AngleAxis(Mathf.Sin(age * 9f + scatterPhase) * 18f, Vector3.up) * scatterDirection;
            direction += Vector3.up * Mathf.Sin(age * 7f + scatterPhase) * 0.1f;
            transform.rotation = Quaternion.LookRotation(direction.normalized);
            flightSpeed = Mathf.Min(speed, 8f);
        }
        else
        {
            // Follow live aim throughout guidance, rather than locking its first sample.
            if (guide != null && guide.isActiveAndEnabled) guidancePoint = guide.AimPoint;
            if (target != null && !target.IsDead && target.isActiveAndEnabled && CombatPhysics.Visible(transform.position, target.DamagePoint, owner, target.transform))
                guidancePoint = target.DamagePoint;
            Vector3 desired = guidancePoint - transform.position;
            if (desired.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(Vector3.RotateTowards(transform.forward, desired.normalized, Mathf.Max(1f, turnDegreesPerSecond) * Mathf.Deg2Rad * deltaTime, 0));
            flightSpeed = Mathf.Lerp(Mathf.Min(speed, 8f), speed, Mathf.Clamp01((age - scatterDuration) / 0.18f));
        }
        float step = Mathf.Min(flightSpeed * deltaTime, maximumRange - travelled);
        Collider obstruction = null;
        float distance = step;
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(transform.position, radius, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
            System.Array.Resize(ref overlaps, overlaps.Length * 2);
        for (int i = 0; i < count; i++)
            if (CombatPhysics.IsSolid(overlaps[i], owner)) { obstruction = overlaps[i]; distance = 0; break; }
        while ((count = Physics.SphereCastNonAlloc(transform.position, radius, transform.forward, hits, step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == hits.Length)
            System.Array.Resize(ref hits, hits.Length * 2);
        for (int i = 0; i < count; i++)
            if (CombatPhysics.IsSolid(hits[i].collider, owner) && hits[i].distance <= distance) { distance = hits[i].distance; obstruction = hits[i].collider; }
        Vector3 from = transform.position;
        transform.position += transform.forward * distance;
        MagePlaygroundEncounterBindings.AlertProjectilePass(from, transform.position, radius, owner);
        travelled += distance;
        if (obstruction != null)
        {
            ApprovedMagicVisual.Impact("ArcaneBolt", transform, transform.position);
            launched = false;
            var enemy = obstruction.GetComponentInParent<EnemyHealth>();
            MageAudio.Play(enemy != null && enemy.GetComponent<EnemyShield>()?.IsActive == true ? MageSound.ShieldBlock : MageSound.ArcaneImpact, transform.position);
            if (enemy != null) enemy.ReceiveArcaneDamage(damage * damageMultiplier, owner);
            else
            {
                var practice = obstruction.GetComponentInParent<TrainingPracticeTarget>();
                if (practice != null) practice.ReceiveArcaneDamage(damage * damageMultiplier);
                else foreach (var behaviour in obstruction.GetComponentsInParent<MonoBehaviour>())
                    if (behaviour is IFireDamageReceiver fire) { fire.ReceiveFireDamage(new FireDamage(damage * damageMultiplier, source: owner)); break; }
                    else if (behaviour is IProjectileHitReceiver receiver) { receiver.ReceiveProjectileHit(); break; }
            }
            CombatBurst.Spawn(transform.position, new Color(0.65f, 0.22f, 1), 0.35f, 0.22f, 4);
            Destroy(gameObject);
        }
        else if (travelled >= maximumRange - 0.001f) { launched = false; Destroy(gameObject); }
    }
}

using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(80)]
public sealed class EnemyProjectile : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float speed = 8f;
    [SerializeField, Min(0.01f)] private float radius = 0.18f;
    [SerializeField, Min(0.1f)] private float lifetime = 5f;
    [SerializeField] private TrailRenderer trail;
    private Transform owner;
    private bool launched;
    private float age;

    public float Speed => speed;

    public void Launch(Transform caster, float speedMultiplier = 1f)
    {
        speed *= Mathf.Max(0.1f, speedMultiplier);
        owner = caster;
        launched = true;
        MageAudio.Play(MageSound.EnemyShot, transform.position);
        if (trail != null) trail.Clear();
    }

    private void LateUpdate()
    {
        if (PlayerPauseMenu.BlocksGameplay || Time.deltaTime <= 0f) return;
        if (!launched) return;
        age += Time.deltaTime;
        if (age >= lifetime) { Finish(null); return; }
        foreach (Collider shape in Physics.OverlapSphere(transform.position, radius,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (IsImpactSurface(shape)) { Finish(shape); return; }
        float distance = speed * Time.deltaTime;
        if (distance <= 0f) return;
        Collider target = null;
        float nearest = distance;
        foreach (RaycastHit hit in Physics.SphereCastAll(transform.position, radius, transform.forward,
            distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (IsImpactSurface(hit.collider) && hit.distance <= nearest)
            { target = hit.collider; nearest = hit.distance; }
        transform.position += transform.forward * nearest;
        if (target != null) Finish(target);
    }

    private bool IsImpactSurface(Collider shape)
    {
        if (!CombatPhysics.IsSolid(shape, owner)) return false;
        var fusion=shape.GetComponentInParent<FusionShieldSurface>();
        if(fusion!=null)return fusion.CanBlock(transform.forward);
        return true;
    }

    private void Finish(Collider shape)
    {
        launched = false;
        // Enemy bolts cannot ignite barrels, damage enemies, or break puzzle targets.
        if (shape != null)
        {
            PlayerCombatHealth player = shape.GetComponentInParent<PlayerCombatHealth>();
            var fusion=shape.GetComponentInParent<FusionShieldSurface>();
            bool fusionBlocked=fusion!=null&&fusion.TryBlock(transform.forward,transform.position,owner);
            if (player != null && !fusionBlocked) player.TakeHit();
            SummonedStoneWall wall = shape.GetComponentInParent<SummonedStoneWall>();
            if (wall != null) wall.ReceiveHit(SummonHitType.Normal);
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

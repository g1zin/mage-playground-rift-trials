using System.Collections.Generic;
using UnityEngine;

// Discover recipients before applying effects so disappearing hulls cannot change results.
public sealed class ExplosionDispatcher : MonoBehaviour
{
    private readonly Queue<ExplosiveBarrel> pending = new Queue<ExplosiveBarrel>();
    private readonly List<ExplosiveBarrel> barrels = new List<ExplosiveBarrel>();
    private readonly HashSet<EnemyHealth> enemies = new HashSet<EnemyHealth>();
    private readonly HashSet<SummonedStoneWall> walls = new HashSet<SummonedStoneWall>();
    private readonly Dictionary<EnemyHealth, Vector3> alerts = new Dictionary<EnemyHealth, Vector3>();
    private readonly Dictionary<BlastPushable, Blast> props = new Dictionary<BlastPushable, Blast>();
    private Collider[] overlaps = new Collider[32];
    private RaycastHit[] rays = new RaycastHit[32];
    private struct Blast { public Vector3 Origin; public float Radius, Strength; }
    public static void Trigger(ExplosiveBarrel barrel)
    {
        if (barrel == null || !barrel.Reserve()) return;
        var dispatcher = new GameObject("Explosion chain").AddComponent<ExplosionDispatcher>();
        dispatcher.pending.Enqueue(barrel);
        dispatcher.Process();
    }
    private void Update() { Process(); }
    private void Process()
    {
        int budget = 32;
        while (pending.Count > 0 && budget-- > 0)
        {
            ExplosiveBarrel barrel = pending.Dequeue();
            if (barrel == null) continue;
            barrels.Add(barrel);
            int count;
            float alertRadius = barrel.ExplosionRadius * 2f;
            while ((count = Physics.OverlapSphereNonAlloc(barrel.Origin, alertRadius,
                overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
                System.Array.Resize(ref overlaps, overlaps.Length * 2);
            for (int i = 0; i < count; i++)
            {
                Collider shape = overlaps[i];
                ExplosiveBarrel other = shape.GetComponentInParent<ExplosiveBarrel>();
                EnemyHealth enemy = shape.GetComponentInParent<EnemyHealth>();
                BlastPushable prop = shape.GetComponentInParent<BlastPushable>();
                SummonedStoneWall wall = shape.GetComponentInParent<SummonedStoneWall>();
                Transform recipient = other != null ? other.transform : enemy != null ? enemy.transform : prop != null ? prop.transform : wall != null ? wall.transform : null;
                if (recipient == null || recipient == barrel.transform) continue;
                Vector3 point = other != null ? other.Origin : enemy != null ? enemy.DamagePoint : prop != null ? prop.GetComponent<Rigidbody>().worldCenterOfMass : wall.Bounds.ClosestPoint(barrel.Origin);
                float distance = Vector3.Distance(barrel.Origin, point);
                if (enemy != null && !enemy.IsDead && distance <= alertRadius) alerts[enemy] = barrel.Origin;
                if (distance > barrel.ExplosionRadius || !Visible(barrel.Origin, point, barrel.transform, recipient)) continue;
                if (other != null && other.Reserve()) pending.Enqueue(other);
                if (enemy != null && !enemy.IsDead) enemies.Add(enemy);
                if (wall != null && wall.IsAlive) walls.Add(wall);
                if (prop != null)
                {
                    float strength = 1f - distance / barrel.ExplosionRadius;
                    if (!props.TryGetValue(prop, out Blast previous) || strength > previous.Strength)
                        props[prop] = new Blast { Origin = barrel.Origin, Radius = barrel.ExplosionRadius, Strength = strength };
                }
            }
        }
        if (pending.Count > 0) return;
        foreach (var alert in alerts) if (alert.Key != null) alert.Key.GetComponent<CombatEnemyBrain>()?.AlertToExplosion(alert.Value);
        foreach (ExplosiveBarrel barrel in barrels) if (barrel != null) barrel.Detonate();
        foreach (EnemyHealth enemy in enemies) if (enemy != null) enemy.ReceiveExplosion(alerts[enemy]);
        foreach (SummonedStoneWall wall in walls) if (wall != null) wall.ReceiveHit(SummonHitType.Explosion);
        foreach (var pair in props) if (pair.Key != null) pair.Key.Push(pair.Value.Origin, pair.Value.Radius);
        enabled = false;
        Destroy(gameObject);
    }
    private bool Visible(Vector3 start, Vector3 end, Transform source, Transform target)
    {
        Vector3 direction = end - start;
        int count;
        while ((count = Physics.RaycastNonAlloc(start, direction.normalized, rays, direction.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == rays.Length)
            System.Array.Resize(ref rays, rays.Length * 2);
        for (int i = 0; i < count; i++)
        {
            Collider shape = rays[i].collider;
            if (shape.transform.IsChildOf(source) || shape.transform.IsChildOf(target) ||
                shape.GetComponentInParent<EnemyHealth>() != null || shape.GetComponentInParent<ExplosiveBarrel>() != null ||
                shape.GetComponentInParent<BlastPushable>() != null || shape.GetComponentInParent<FireProjectile>() != null ||
                shape.GetComponentInParent<EnemyProjectile>() != null || shape.GetComponentInParent<PlayerCombatHealth>() != null) continue;
            return false;
        }
        return true;
    }
}

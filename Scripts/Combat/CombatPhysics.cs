using UnityEngine;

public static class CombatPhysics
{
    // Resolve an overlap to a surface, including an origin already inside a solid.
    // Raycasts must start outside that solid so blast visibility cannot leak through it.
    public static void ImpactContact(Collider shape, Vector3 center, Vector3 incoming, out Vector3 point, out Vector3 normal)
    {
        point = shape.ClosestPoint(center); normal = center - point;
        if (normal.sqrMagnitude > .000001f) { normal.Normalize(); return; }
        Vector3 direction = incoming.sqrMagnitude > .000001f ? incoming.normalized : Vector3.down;
        float distance = shape.bounds.size.magnitude + 1;
        if (shape.Raycast(new Ray(center - direction * distance, direction), out var hit, distance + .1f) ||
            shape.Raycast(new Ray(center + Vector3.up * distance, Vector3.down), out hit, distance + .1f))
        { point = hit.point; normal = hit.normal; return; }
        normal = -direction;
    }
    private static RaycastHit[] visibilityHits = new RaycastHit[32];
    public static bool IsSolid(Collider hit, Transform owner)
    {
        return hit != null && (owner == null || !hit.transform.IsChildOf(owner)) &&
            hit.GetComponentInParent<FireProjectile>() == null &&
            hit.GetComponentInParent<IceProjectile>() == null &&
            hit.GetComponentInParent<ArcaneProjectile>() == null &&
            hit.GetComponentInParent<EnemyProjectile>() == null;
    }

    public static bool Visible(Vector3 origin, Vector3 target, Transform source, Transform destination)
    {
        Vector3 delta = target - origin;
        if (delta.sqrMagnitude < 0.0001f) return true;
        int count = SkillPhysics.Ray(new Ray(origin, delta.normalized), delta.magnitude, ref visibilityHits);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = visibilityHits[i];
            if (!IsSolid(hit.collider, source) || destination != null && hit.transform.IsChildOf(destination)) continue;
            // Actors do not shield one another from a blast or conceal the player from a sentinel.
            if (hit.collider.GetComponentInParent<EnemyHealth>() != null) continue;
            return false;
        }
        return true;
    }
}

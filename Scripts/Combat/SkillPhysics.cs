using UnityEngine;

// Grow saturated query buffers instead of silently losing targets in busy fights.
public static class SkillPhysics
{
    public static int Overlap(Vector3 center, float radius, ref Collider[] buffer)
    {
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(center, radius, buffer,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == buffer.Length)
            System.Array.Resize(ref buffer, buffer.Length * 2);
        return count;
    }

    public static int Ray(Ray ray, float distance, ref RaycastHit[] buffer)
    {
        int count;
        while ((count = Physics.RaycastNonAlloc(ray, buffer, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == buffer.Length)
            System.Array.Resize(ref buffer, buffer.Length * 2);
        return count;
    }

    public static bool IsActorOrProjectile(Collider shape)
    {
        return shape.GetComponentInParent<PlayerCombatHealth>() != null ||
            shape.GetComponentInParent<EnemyHealth>() != null ||
            shape.GetComponentInParent<FireProjectile>() != null ||
            shape.GetComponentInParent<IceProjectile>() != null ||
            shape.GetComponentInParent<ArcaneProjectile>() != null ||
            shape.GetComponentInParent<EnemyProjectile>() != null ||
            shape.GetComponentInParent<EnemyMine>() != null;
    }
}

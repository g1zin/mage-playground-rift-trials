using System.Collections.Generic;
using UnityEngine;

public sealed class GraspingRootsField : MonoBehaviour
{
    private Collider[] overlaps = new Collider[32];
    private readonly HashSet<EnemyHealth> affected = new HashSet<EnemyHealth>();
    private Transform owner;
    private float expiresAt, nextPulse, radius, rootDuration;
    public int AffectedCount => affected.Count;

    public void Summon(Transform caster, Vector3 point, float fieldRadius, float lifetime, float immobilizeDuration)
    {
        owner = caster;
        radius = fieldRadius;
        rootDuration = immobilizeDuration;
        expiresAt = Time.time + lifetime;
        nextPulse = 0;
        affected.Clear();
        transform.position = point;
        transform.localScale = Vector3.one * fieldRadius;
        gameObject.SetActive(true);
        ApprovedMagicVisual.Attach("GraspingRoots", transform, .4f);
        Pulse();
    }

    public void Pulse()
    {
        nextPulse = Time.time + 0.15f;
        int count = SkillPhysics.Overlap(transform.position, radius, ref overlaps);
        for (int i=0;i<count;i++)
        {
            var enemy = overlaps[i].GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.IsDead || affected.Contains(enemy) ||
                !CombatPhysics.Visible(transform.position + Vector3.up * 0.1f, enemy.DamagePoint, transform, enemy.transform)) continue;
            var status = enemy.GetComponent<EnemyControlStatus>();
            if (status != null && status.ApplyRoot(rootDuration, owner)) affected.Add(enemy);
        }
    }

    private void Update()
    {
        if (Time.time >= expiresAt) { gameObject.SetActive(false); return; }
        if (Time.time >= nextPulse) Pulse();
    }
    private void OnDisable() { affected.Clear(); }
}

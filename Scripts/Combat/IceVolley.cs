using System.Collections.Generic;
using UnityEngine;

// Shared only by the three projectiles in one fully charged release.
public sealed class IceVolley
{
    private readonly HashSet<EnemyHealth> protectedTargets = new HashSet<EnemyHealth>();
    private readonly HashSet<EnemyHealth> frozenTargets = new HashSet<EnemyHealth>();

    public void Hit(EnemyHealth target, Transform owner)
    {
        if (target == null || target.IsDead) return;
        if (target.GetComponent<EnemyShield>()?.IsActive == true) protectedTargets.Add(target);
        // Breaking a shield with earlier spikes never grants freeze in this volley.
        if (protectedTargets.Contains(target) || !frozenTargets.Add(target)) return;
        var status = target.GetComponent<EnemyControlStatus>();
        if (status == null) status = target.gameObject.AddComponent<EnemyControlStatus>();
        if (status.ApplyFreeze(1f, owner)) PlayerCombatFeedback.Report(owner, CombatFeedbackKind.Frozen);
    }
}

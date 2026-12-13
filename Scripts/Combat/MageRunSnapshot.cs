using System;
using MagePlayground.Cosmetics;

// Detached character state. The checkpoint format stores cosmetic asset names separately.
[Serializable]
public sealed class MageRunSnapshot
{
    [Serializable] public sealed class Skill { public string id; public int rank; public float cooldown; }
    [Serializable] public sealed class Talent { public string id; public int purchases; }
    [Serializable] public sealed class FusionCooldown { public string id; public float remaining; }
    public string fusion;
    public FusionCooldown[] fusionCooldowns=Array.Empty<FusionCooldown>();
    public Talent[] talents = Array.Empty<Talent>();
    public string runId;
    public MageSchool school;
    public float elapsedSeconds;
    public long experience;
    public int talentPointsSpent;
    public Skill[] skills;
    public string primary;
    public string secondary;
    public string[] common;
    public int healthHits, shieldHits;
    public int healthPotions;
    public float invulnerabilityRemaining, ultimateCooldown;
    public bool epicStaff;
    public bool finalGuardianDefeated, epicRewardCollected;
    public CosmeticEquipmentDefinition hat, shoulders;
    public float stamina = SprintStaminaState.Maximum, staminaRecovery;
    public bool staminaExhausted;
    public string[] explorationRewards = Array.Empty<string>();
    public long pendingExplorationExperience;
    public float explorationCompletedAt = -1f;

    public int Rank(string id)
    {
        if (skills != null) foreach (var skill in skills) if (skill != null && skill.id == id) return skill.rank;
        return 0;
    }
    public float Cooldown(string id)
    {
        if (skills != null) foreach (var skill in skills) if (skill != null && skill.id == id) return skill.cooldown;
        return 0f;
    }
}

using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Combat/Skill Progression")]
public sealed class SkillProgressionDefinition : ScriptableObject
{
    public const string Fire = "firebolt", Ice = "ice-spike", Arcane = "arcane-bolt", Shield = "magic-shield";
    [Tooltip("Permanent unique save/catalog identifier; independent of display name and enum.")]
    public string skillId;
    public string displayName;
    [Min(0)] public int startingRank;
    public GameObject scrollVisual;
    public Rank[] ranks = { new Rank(), new Rank(), new Rank() };
    public int MaximumRank => ranks == null ? 0 : ranks.Length;
    public Rank At(int rank) => rank > 0 && rank <= MaximumRank ? ranks[rank - 1] : null;

    [Serializable]
    public sealed class Rank
    {
        internal Rank Copy() => (Rank)MemberwiseClone();
        [TextArea] public string description;
        public bool fireCharging;
        [Range(1, 3)] public int iceSpikes = 1;
        [Min(1)] public int protectionHits = 1;
        [Min(0.1f)] public float damageMultiplier = 1;
        [Min(0.1f)] public float cooldownMultiplier = 1;
        [Min(0.1f)] public float rangeMultiplier = 1;
        [Min(0.1f)] public float radiusMultiplier = 1;
        [Min(0.1f)] public float durationMultiplier = 1;
        [Min(0.1f)] public float strengthMultiplier = 1;
        [Min(0.1f)] public float projectileSpeedMultiplier = 1;
        [Min(0)] public float resourceCostMultiplier = 1;
        [Min(0.1f)] public float chargeTimeMultiplier = 1;
        [Min(1)] public float chargedCostMultiplier = 2;
    }
}

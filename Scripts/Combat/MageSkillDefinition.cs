using UnityEngine;

public enum MageSkillType { StoneWall, WindGust, GraspingRoots, BlinkStep,
    ArcaneVortex, ThornSpear, IcePrison, FireDragon, ChainLightning, GravityWell }

[CreateAssetMenu(menuName = "Combat/Mage Skill")]
public sealed class MageSkillDefinition : ScriptableObject
{
    public MageSkillType type;
    public SkillProgressionDefinition progression;
    public string displayName;
    public string shortName;
    public Color color = Color.white;
    [Min(0)] public float cooldown = 8;
    [Min(0)] public float windup = 0.38f;
    [Min(0.1f)] public float range = 16;
    [Min(0.1f)] public float radius = 3;
    [Min(0.1f)] public float duration = 5;
    [Min(0)] public float strength = 3;
    public GameObject summonPrefab;
    public GameObject projectilePrefab;
    // Serialized enum values and progression IDs intentionally remain stable.
    public bool NeedsGroundTarget => type == MageSkillType.StoneWall || type == MageSkillType.GraspingRoots ||
        type == MageSkillType.ArcaneVortex || type == MageSkillType.IcePrison ||
        type == MageSkillType.ChainLightning || type == MageSkillType.GravityWell;
}

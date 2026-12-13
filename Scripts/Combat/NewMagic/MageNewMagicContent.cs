using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class MageNewMagicContent
{
    public static readonly string[] Ids = { "arcane-vortex", "thorn-spear", "ice-prison", "fire-dragon", "chain-lightning", "gravity-well" };
    public static bool IsNewId(string id) => id != null && Array.IndexOf(Ids, id) >= 0;
    public static bool IsNew(MageSkillType type) => type >= MageSkillType.ArcaneVortex && type <= MageSkillType.GravityWell;
    public static bool Supports(GameObject player) => player.GetComponent<MageLoadoutController>() != null &&
        (MageVfxResources.IsGameplay(player.scene) || player.scene.path == "Assets/Scenes/WizardTrainingGround.unity");
    public static MageSkillDefinition[] Skills => Resources.LoadAll<MageSkillDefinition>("MageSkills/Definitions").OrderBy(s => (int)s.type).ToArray();
    public static SkillProgressionDefinition[] ExtendCatalog(SkillProgressionDefinition[] original, GameObject player)
    {
        if (!Supports(player)) return original;
        var result = new List<SkillProgressionDefinition>(original);
        foreach (var skill in Skills)
            if (skill.progression != null && !result.Any(p => p != null && p.skillId == skill.progression.skillId)) result.Add(skill.progression);
        return result.ToArray();
    }
}

// Compatibility adapters for immutable serialized display fields. Only presentation calls these.
public static class RiftContent
{
    public static string LocalizedName(this MageSkillDefinition value)=>RiftText.FromAsset(value.displayName);
    public static string LocalizedName(this SkillProgressionDefinition value)=>RiftText.FromAsset(value.displayName);
    public static string LocalizedName(this MageSpecializationData value)=>RiftText.FromAsset(value.displayName);
    public static string LocalizedName(this EpicStaffData value)=>RiftText.FromAsset(value.displayName);
    public static string LocalizedName(this UltimateAbilityData value)=>RiftText.FromAsset(value.displayName);
    public static string LocalizedShortName(this MageSkillDefinition value)=>RiftText.FromAsset(value.shortName);
    public static string LocalizedTitle(this TalentTreeDefinition.Node value)=>RiftText.FromAsset(value.title);
    public static string LocalizedTitle(this TalentTreeDefinition.Branch value)=>RiftText.FromAsset(value.title);
    public static string LocalizedTitle(this MageFusionCatalog.Recipe value)=>RiftText.FromAsset(value.title);
    public static string LocalizedDescription(this TalentTreeDefinition.Node value)=>RiftText.FromAsset(value.description);
    public static string LocalizedDescription(this MageFusionCatalog.Recipe value)=>RiftText.FromAsset(value.description);
    public static string LocalizedDescription(this SkillProgressionDefinition.Rank value)=>RiftText.FromAsset(value.description);
}

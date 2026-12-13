using UnityEngine;
using MagePlayground.Cosmetics;

public enum MageSchool { Fire, Frost, Arcane }

[CreateAssetMenu(menuName = "Mage Playground/Specialization")]
public sealed class MageSpecializationData : ScriptableObject
{
    public MageSchool school;
    public string displayName;
    public Color color = Color.white;
    public SkillProgressionDefinition startingSpell;
    public CosmeticEquipmentDefinition hat, shoulders;
    [Tooltip("Skinned robe compatible with the existing humanoid bone names.")]
    public GameObject robe;
    [Tooltip("Original school staff used before collecting the ultimate reward.")]
    public EpicStaffData startingStaff;
    public EpicStaffData staff;
    public bool HasCompleteVisuals => robe != null && hat != null && shoulders != null && staff != null && staff.visual != null;
}

// Only the choice crosses scenes. Learned ranks, boss state and equipment are scene-local.
public static class MageSelectionState
{
    public static MageSchool Selected { get; private set; } = MageSchool.Fire;
    public static void Select(MageSchool school) => Selected = school;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => Selected = MageSchool.Fire;
}

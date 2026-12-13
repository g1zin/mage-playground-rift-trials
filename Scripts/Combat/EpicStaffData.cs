using UnityEngine;

[CreateAssetMenu(menuName = "Mage Playground/Epic Staff")]
public sealed class EpicStaffData : ScriptableObject
{
    public MageSchool school;
    public string displayName;
    public GameObject visual;
    public HumanBodyBones hand = HumanBodyBones.LeftHand;
    public Vector3 localPosition, localEulerAngles;
    public Vector3 localScale = Vector3.one;
    public UltimateAbilityData ultimate;
}

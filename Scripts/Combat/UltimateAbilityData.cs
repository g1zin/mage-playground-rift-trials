using UnityEngine;

[CreateAssetMenu(menuName = "Mage Playground/Ultimate")]
public sealed class UltimateAbilityData : ScriptableObject
{
    public MageSchool school;
    public string displayName;
    [Min(0)] public float cooldownSeconds = 30;
    [Min(0)] public float resourceCost;
}

// School effects share this activation contract and the existing staff unlock gate.
public interface IUltimateEffect
{
    bool TryActivate(GameObject owner, UltimateAbilityData definition);
}
public interface ISpellResource
{
    bool CanSpend(float amount);
    void Spend(float amount);
}

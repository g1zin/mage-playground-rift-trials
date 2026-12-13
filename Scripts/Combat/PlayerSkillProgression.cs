using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-300)]
[DisallowMultipleComponent]
public sealed partial class PlayerSkillProgression : MonoBehaviour
{
    [SerializeField] private SkillProgressionDefinition[] catalog = Array.Empty<SkillProgressionDefinition>();
    [SerializeField, Tooltip("Enable XP and paid rank upgrades. Disabled preserves legacy scroll upgrades in study scenes.")]
    private bool useTalentPoints;
    [SerializeField, Min(1)] private int firstLevelExperience = 100;
    [SerializeField, Min(0)] private int experienceIncreasePerLevel = 25;
    private readonly Dictionary<string, SkillProgressionDefinition> definitions = new Dictionary<string, SkillProgressionDefinition>();
    private readonly Dictionary<string, int> learned = new Dictionary<string, int>();
    private PlayerExperienceState experience;
    public bool UsesTalentPoints => useTalentPoints;
    public int Level => experience?.Level ?? 1;
    public int MaximumLevel => PlayerExperienceState.MaximumLevel;
    public long TotalExperience => experience?.TotalExperience ?? 0;
    public long ExperienceInLevel => experience?.ExperienceInLevel ?? 0;
    public long ExperienceToNextLevel => experience?.ExperienceToNextLevel ?? 0;
    public long MaximumExperience => experience?.MaximumExperience ?? 0;
    public int AvailableTalentPoints => experience?.AvailableTalentPoints ?? 0;
    public int TotalTalentPointsEarned => experience?.TotalTalentPointsEarned ?? 0;
    public int TotalTalentPointsSpent => experience?.TotalTalentPointsSpent ?? 0;
    public IReadOnlyList<SkillProgressionDefinition> Catalog => catalog;
    public event Action<SkillProgressionDefinition, int> Changed;
    // Raised after XP/points and ranks have finished changing, for future P1B/P1C views.
    public event Action ProgressChanged;
    System.Func<string> discoveryText;
    public string LastDiscovery => discoveryText?.Invoke();
    public float DiscoveryUntil { get; private set; }

    private void Awake()
    {
        catalog = MageNewMagicContent.ExtendCatalog(catalog, gameObject);
        experience = new PlayerExperienceState(Mathf.Max(1, firstLevelExperience), Mathf.Max(0, experienceIncreasePerLevel));
        foreach (var definition in catalog)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.skillId) || definition.MaximumRank == 0 || definitions.ContainsKey(definition.skillId))
            { Debug.LogError("Skill catalog contains a missing, invalid or duplicate skill.", this); continue; }
            definitions.Add(definition.skillId, definition);
            var loadout = GetComponent<MageLoadoutController>();
            bool basic = definition.skillId == SkillProgressionDefinition.Fire || definition.skillId == SkillProgressionDefinition.Ice || definition.skillId == SkillProgressionDefinition.Arcane;
            int initial = loadout != null && loadout.Specialization != null && basic ? (loadout.Specialization.startingSpell == definition ? 1 : 0) : definition.startingRank;
            learned.Add(definition.skillId, useTalentPoints ? (initial > 0 ? 1 : 0) : Mathf.Clamp(initial, 0, definition.MaximumRank));
        }
        InitializeTalentTree();
    }

    public int Rank(string id) => id != null && learned.TryGetValue(id, out int rank) ? rank : 0;
    public SkillProgressionDefinition Definition(string id) => id != null && definitions.TryGetValue(id, out var definition) ? definition : null;
    public SkillProgressionDefinition.Rank Stats(string id) => EffectiveStats(id);
    private bool CanChange => isActiveAndEnabled && !PlayerPauseMenu.BlocksGameplay && GetComponent<PlayerCombatHealth>()?.IsDead != true;
    private bool IsRegistered(SkillProgressionDefinition definition) => definition != null && Definition(definition.skillId) == definition;
    public bool CanUnlock(string id) => Definition(id) != null && Rank(id) == 0;
    public bool CanUpgrade(string id) => useTalentPoints && AvailableTalentPoints > 0 && Rank(id) > 0 &&
        Rank(id) < Mathf.Min(3, Definition(id).MaximumRank);

    public int GrantExperience(long amount)
    {
        if (!useTalentPoints || !CanChange || amount <= 0 || experience == null) return 0;
        long previousExperience = TotalExperience;
        int gained = experience.GrantExperience(amount);
        if (TotalExperience != previousExperience) ProgressChanged?.Invoke();
        return gained;
    }

    public bool Unlock(string id)
    {
        if (UsesTalentTree || !CanChange || !CanUnlock(id)) return false;
        ApplyRank(Definition(id), 1);
        return true;
    }

    public bool Unlock(SkillProgressionDefinition definition) => IsRegistered(definition) && Unlock(definition.skillId);

    public bool Upgrade(string id) => Upgrade(id, false);
    public bool UpgradeFromMenu(string id) => Upgrade(id, true);
    private bool Upgrade(string id, bool fromMenu)
    {
        if (UsesTalentTree) return fromMenu && BuyTalentFromMenu(id);
        bool allowed = fromMenu ? isActiveAndEnabled && GetComponent<PlayerPauseMenu>()?.CanManageBuild == true &&
            GetComponent<PlayerAbilityLoadout>()?.CanEditFromMenu(out _) == true : CanChange;
        if (!allowed || !CanUpgrade(id) || !experience.TrySpendTalentPoint()) return false;
        ApplyRank(Definition(id), Rank(id) + 1);
        return true;
    }

    public bool Upgrade(SkillProgressionDefinition definition) => IsRegistered(definition) && Upgrade(definition.skillId);

    internal bool TryPrepareRunRestore(MageRunSnapshot snapshot, out PlayerExperienceState restored)
    {
        restored = null;
        if (!useTalentPoints || snapshot == null || snapshot.experience < 0 || snapshot.talentPointsSpent < 0 ||
            snapshot.skills == null || snapshot.skills.Length != definitions.Count) return false;
        var candidate = new PlayerExperienceState(Mathf.Max(1, firstLevelExperience), Mathf.Max(0, experienceIncreasePerLevel));
        if (snapshot.experience > candidate.MaximumExperience) return false;
        candidate.GrantExperience(snapshot.experience);
        if (snapshot.talentPointsSpent > candidate.TotalTalentPointsEarned) return false;
        var ids = new HashSet<string>(); int upgrades = 0;
        foreach (var skill in snapshot.skills)
        {
            if (skill == null || skill.id == null || !ids.Add(skill.id) || Definition(skill.id) == null ||
                skill.rank < 0 || skill.rank > Mathf.Min(3, Definition(skill.id).MaximumRank)) return false;
            upgrades += Mathf.Max(0, skill.rank - 1);
        }
        if (UsesTalentTree ? !ValidateTalentSnapshot(snapshot) : upgrades != snapshot.talentPointsSpent) return false;
        for (int i = 0; i < snapshot.talentPointsSpent; i++) candidate.TrySpendTalentPoint();
        restored = candidate; return true;
    }

    internal void RestoreRun(MageRunSnapshot snapshot, PlayerExperienceState restored)
    {
        experience = restored;
        foreach (var skill in snapshot.skills) learned[skill.id] = skill.rank;
        RestoreTalents(snapshot);
        ProgressChanged?.Invoke();
    }

    public bool CanCollect(SkillProgressionDefinition definition) => !UsesTalentTree && IsRegistered(definition) &&
        (useTalentPoints ? CanUnlock(definition.skillId) : Rank(definition.skillId) < definition.MaximumRank);

    public bool Collect(SkillProgressionDefinition definition)
    {
        if (!CanChange || !CanCollect(definition)) return false;
        if (useTalentPoints) return Unlock(definition);
        ApplyRank(definition, Rank(definition.skillId) + 1);
        return true;
    }

    public bool CanCollectDuplicateScroll(SkillProgressionDefinition definition) => !UsesTalentTree && useTalentPoints && CanChange &&
        IsRegistered(definition) && Rank(definition.skillId) > 0 && Level < MaximumLevel;
    public bool CollectDuplicateScroll(SkillProgressionDefinition definition, int amount)
    {
        if (amount <= 0 || !CanCollectDuplicateScroll(definition)) return false;
        long before = TotalExperience;
        GrantExperience(amount);
        if (TotalExperience == before) return false;
        long gained=TotalExperience-before;
        discoveryText = () => definition.LocalizedName() + RiftText.Get("gameplay.already_learned") + gained + " XP";
        DiscoveryUntil = Time.unscaledTime + 5;
        return true;
    }

    private void ApplyRank(SkillProgressionDefinition definition, int rank)
    {
        learned[definition.skillId] = rank;
        InvalidateTalentStats();
        discoveryText = () => (rank == 1 ? RiftText.Get("gameplay.learned") : RiftText.Get("gameplay.upgraded")) + definition.LocalizedName() + RiftText.Get("gameplay.rank_3") + rank + "\n" + definition.At(rank).LocalizedDescription();
        DiscoveryUntil = Time.unscaledTime + 5;
        Changed?.Invoke(definition, rank);
        ProgressChanged?.Invoke();
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class PlayerSkillProgression
{
    public TalentTreeDefinition TalentTree { get; private set; }
    public bool UsesTalentTree => useTalentPoints && TalentTree != null && GetComponent<PlayerRunSession>() != null;
    public int Revision { get; private set; }
    readonly Dictionary<string, int> initialRanks = new Dictionary<string, int>();
    readonly Dictionary<string, int> purchases = new Dictionary<string, int>();
    readonly Dictionary<string, SkillProgressionDefinition.Rank> effectiveStats = new Dictionary<string, SkillProgressionDefinition.Rank>();

    void InitializeTalentTree()
    {
        if (!useTalentPoints || GetComponent<PlayerRunSession>() == null) return;
        TalentTree = Resources.Load<TalentTreeDefinition>("Talents/RiftTalentTree");
        if (TalentTree == null) { Debug.LogError("Missing Rift talent tree asset.", this); return; }
        if (!TalentTree.Validate(out string error)) { Debug.LogError(error, this); TalentTree = null; return; }
        foreach (var node in TalentTree.nodes)
            if (!node.IsPassive && !node.IsFusion && Definition(node.skillId) == null)
            { Debug.LogError("Talent references missing skill: " + node.skillId, this); TalentTree = null; return; }
        foreach (var pair in learned) initialRanks[pair.Key] = pair.Value;
    }

    // Only the authored starting loadout uses this free grant. Pickups cannot bypass purchases.
    internal bool UnlockStartingSkill(SkillProgressionDefinition definition)
    {
        if (!UsesTalentTree) return Unlock(definition);
        if (!IsRegistered(definition) || Rank(definition.skillId) > 0) return false;
        initialRanks[definition.skillId] = 1;
        ApplyRank(definition, 1); return true;
    }
    public int TalentRank(string id)
    {
        var node = TalentTree?.Find(id);
        return node == null ? 0 : node.IsPassive || node.IsFusion ? PurchasedRanks(id) : Rank(node.skillId);
    }
    int PurchasedRanks(string id) => purchases.TryGetValue(id, out int rank) ? rank : 0;
    public int MaximumTalentRank(TalentTreeDefinition.Node node) => node == null ? 0 : node.IsPassive || node.IsFusion ? node.PurchaseLimit :
        Mathf.Min(node.maximumRank, Definition(node.skillId)?.MaximumRank ?? 0);
    public bool CanBuyTalent(string id, out string reason)
    {
        reason = RiftText.Get("content.talent_unavailable");
        var node = TalentTree?.Find(id);
        if (!UsesTalentTree || node == null || !isActiveAndEnabled || GetComponent<PlayerCombatHealth>()?.IsDead == true) return false;
        if (GetComponent<PlayerPauseMenu>()?.CanManageBuild != true || GetComponent<PlayerAbilityLoadout>()?.CanEditFromMenu(out _) != true)
        { reason = RiftText.Get("content.open_talents_outside_combat_in_the_arena_wait_until_between_waves"); return false; }
        if (TalentRank(id) >= MaximumTalentRank(node)) { reason = RiftText.Get("content.max_rank_acquired"); return false; }
        if (node.IsFusion)
        {
            if(Level<MageFusionCatalog.UnlockLevel){reason=RiftText.Get("content.combinations_unlock_at_level_15");return false;}
            return MageFusionCatalog.Ingredients(TalentTree.fusions.Find(node.fusionId),this,out reason);
        }
        if (!string.IsNullOrEmpty(node.prerequisite) && TalentRank(node.prerequisite) < node.prerequisiteRank)
        { reason = RiftText.Get("content.requires") + TalentTree.Find(node.prerequisite).LocalizedTitle() + RiftText.Get("gameplay.rank_4") + node.prerequisiteRank + "."; return false; }
        if (AvailableTalentPoints < 1) { reason = RiftText.Get("content.level_up_to_earn_a_talent_point"); return false; }
        reason = null; return true;
    }
    public bool BuyTalentFromMenu(string id)
    {
        if (!CanBuyTalent(id, out _)) return false;
        var node = TalentTree.Find(id);
        if(!node.IsFusion&&!experience.TrySpendTalentPoint())return false;
        purchases[id] = PurchasedRanks(id) + 1;
        if (!node.IsPassive && !node.IsFusion) ApplyRank(Definition(node.skillId), Rank(node.skillId) + 1);
        else
        {
            InvalidateTalentStats();
            discoveryText = () => node.LocalizedTitle() + RiftText.Get("content.acquired");
            DiscoveryUntil = Time.unscaledTime + 5;
            ProgressChanged?.Invoke();
            MageAudio.Play(MageSound.SkillLearn, transform.position,MageAudioLane.Interface);
        }
        // Fill only a vacant slot. Never displace a chosen skill or change key bindings.
        var loadout = GetComponent<PlayerAbilityLoadout>();
        if (!node.IsPassive && !node.IsFusion && PlayerAbilityLoadout.IsCommon(node.skillId) && !loadout.IsEquipped(node.skillId))
            for (int i = 0; i < PlayerAbilityLoadout.CommonSlotCount; i++) if (loadout.Common(i) == null)
            { loadout.TryEquipCommonFromMenu(i, node.skillId); break; }
        return true;
    }
    void InvalidateTalentStats() { Revision++; effectiveStats.Clear(); }
    SkillProgressionDefinition.Rank EffectiveStats(string id)
    {
        var source = Definition(id)?.At(Rank(id));
        if (source == null || !UsesTalentTree) return source;
        if (effectiveStats.TryGetValue(id, out var cached)) return cached;
        var result = source.Copy();
        foreach (var node in TalentTree.nodes) if (node.IsPassive)
        {
            int rank = TalentRank(node.id);
            result.cooldownMultiplier *= node.CooldownAt(rank);
            result.damageMultiplier *= node.DamageAt(rank);
        }
        effectiveStats[id] = result; return result;
    }
    internal MageRunSnapshot.Talent[] CaptureTalents()
    {
        var result = new List<MageRunSnapshot.Talent>();
        foreach (var pair in purchases) result.Add(new MageRunSnapshot.Talent { id = pair.Key, purchases = pair.Value });
        result.Sort((a,b) => string.CompareOrdinal(a.id,b.id)); return result.ToArray();
    }
    bool ValidateTalentSnapshot(MageRunSnapshot snapshot)
    {
        if (snapshot.talents == null) return false;
        var paid = new Dictionary<string, int>(); long spent = 0;
        foreach (var item in snapshot.talents)
        {
            var node = item == null ? null : TalentTree.Find(item.id);
            if (node == null || paid.ContainsKey(item.id) || item.purchases < 1 || item.purchases > MaximumTalentRank(node)) return false;
            paid.Add(item.id, item.purchases); if(!node.IsFusion)spent += item.purchases;
            if(node.IsFusion)
            {
                var levelState=new PlayerExperienceState(Mathf.Max(1,firstLevelExperience),Mathf.Max(0,experienceIncreasePerLevel));levelState.GrantExperience(snapshot.experience);
                if(levelState.Level<MageFusionCatalog.UnlockLevel||!MageFusionCatalog.SnapshotIngredients(TalentTree.fusions.Find(node.fusionId),snapshot))return false;
            }
        }
        if (spent != snapshot.talentPointsSpent) return false;
        foreach (var pair in definitions)
        {
            int baseline = initialRanks.TryGetValue(pair.Key, out int value) ? value : 0;
            int count = 0;
            foreach (var node in TalentTree.nodes) if (node.skillId == pair.Key && paid.TryGetValue(node.id, out int bought)) count = bought;
            if (snapshot.Rank(pair.Key) != baseline + count) return false;
        }
        foreach (var item in snapshot.talents)
        {
            var node = TalentTree.Find(item.id);
            if (!string.IsNullOrEmpty(node.prerequisite))
            {
                var parent = TalentTree.Find(node.prerequisite);
                int rank = parent.IsPassive ? paid.TryGetValue(parent.id, out int value) ? value : 0 : snapshot.Rank(parent.skillId);
                if (rank < node.prerequisiteRank) return false;
            }
        }
        return true;
    }
    void RestoreTalents(MageRunSnapshot snapshot)
    {
        purchases.Clear();
        if (UsesTalentTree) foreach (var item in snapshot.talents) purchases.Add(item.id, item.purchases);
        InvalidateTalentStats();
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using MagePlayground.Cosmetics;

// Opt-in lifecycle for the final gameplay. Source components remain authoritative.
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerSkillProgression), typeof(PlayerAbilityLoadout))]
public sealed partial class PlayerRunSession : MonoBehaviour
{
    public const string ArenaScene = "Assets/Scenes/MageEndlessArena.unity";
    public const string ExplorationScene = "Assets/Scenes/MagePlayground_01.unity";
    private static MageRunSnapshot pending;
    private static string destination;
    [NonSerialized] private MageRunSnapshot incoming;
    private PlayerSkillProgression progression;
    private PlayerAbilityLoadout abilities;
    private bool transitioning;
    [SerializeField] private ExplorationSpawnPortal endlessEntrancePrefab;
    [SerializeField] private Vector3 endlessEntrancePosition = new Vector3(12, .04f, 147);
    public ExplorationSpawnPortal EndlessEntrance { get; private set; }
    private readonly HashSet<string> explorationRewards = new HashSet<string>();
    private long pendingExplorationExperience;
    public int DefeatedEnemies { get { int count = 0; foreach (var key in explorationRewards) if (key.StartsWith("enemy:", StringComparison.Ordinal)) count++; return count; } }
    public int CompletedEncounters { get { int count = 0; foreach (var key in explorationRewards) if (key.StartsWith("encounter:", StringComparison.Ordinal)) count++; return count; } }
    public float ExplorationCompletedAt { get; private set; } = -1f;
    public bool HasExplorationReward(string id) => id != null && explorationRewards.Contains(id);
    public bool AwardExplorationReward(string id, int experience)
    {
        if (string.IsNullOrWhiteSpace(id) || experience < 0 || GetComponent<PlayerCombatHealth>()?.IsDead == true ||
            !(id.StartsWith("enemy:", StringComparison.Ordinal) || id.StartsWith("encounter:", StringComparison.Ordinal)) || !explorationRewards.Add(id)) return false;
        pendingExplorationExperience += Math.Min((long)experience, Math.Max(0, progression.MaximumExperience - progression.TotalExperience - pendingExplorationExperience));
        FlushExplorationExperience();
        if (CompletedEncounters == 5 && ExplorationCompletedAt < 0) ExplorationCompletedAt = ElapsedSeconds;
        return true;
    }
    private void FlushExplorationExperience()
    {
        if (pendingExplorationExperience <= 0 || PlayerPauseMenu.BlocksGameplay || !progression.isActiveAndEnabled || GetComponent<PlayerCombatHealth>()?.IsDead == true) return;
        progression.GrantExperience(pendingExplorationExperience); pendingExplorationExperience = 0;
    }
    public string RunId { get; private set; }
    public float ElapsedSeconds { get; private set; }
    public bool RestoredFromTransition { get; private set; }
    public bool FinalGuardianDefeated { get; private set; }
    public bool EpicRewardCollected { get; private set; }
    public bool CanEnterEndless => FinalGuardianDefeated && EpicRewardCollected &&
        GetComponent<MageLoadoutController>()?.HasEquippedEpicStaff == true && GetComponent<UltimateAbilityController>()?.IsUnlocked == true;
    internal bool RecordFinalGuardianDefeat(BossRewardController source, EnemyHealth dead)
    {
        if (source == null || source.Player != GetComponent<MageLoadoutController>() || source.FinalGuardian != dead ||
            dead == null || !dead.IsBoss || !dead.IsDead) return false;
        FinalGuardianDefeated = true; return true;
    }
    public bool CanCollectEpicReward(EpicStaffPickup pickup)
    {
        var source = pickup != null ? pickup.GetComponentInParent<BossRewardController>() : null;
        return FinalGuardianDefeated && !EpicRewardCollected && pickup != null && source != null && source.Drop == pickup &&
            source.Player == GetComponent<MageLoadoutController>() && pickup.Staff == source.Player.Specialization?.staff;
    }
    internal void RecordEpicRewardCollection(EpicStaffPickup pickup)
    {
        if (CanCollectEpicReward(pickup) && pickup.Collected && GetComponent<MageLoadoutController>()?.HasEpicStaff == true &&
            GetComponent<UltimateAbilityController>()?.IsUnlocked == true) EpicRewardCollected = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        DiscardPendingTransition();
        SceneManager.sceneLoaded -= SceneLoaded; SceneManager.sceneLoaded += SceneLoaded;
    }
    private static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single && pending != null && scene.path != destination) DiscardPendingTransition();
    }
    public static void DiscardPendingTransition() { pending = null; destination = null; pendingCheckpoint = null; }
    private void Awake()
    {
        progression = GetComponent<PlayerSkillProgression>(); abilities = GetComponent<PlayerAbilityLoadout>();
        if (MageAudio.IsGameplay(gameObject.scene) && GetComponent<PlayerSlotHotkeys>() == null)
            gameObject.AddComponent<PlayerSlotHotkeys>();
        if(progression.UsesTalentTree&&MageAudio.IsGameplay(gameObject.scene)&&GetComponent<PlayerFusionSkills>()==null)
        {gameObject.AddComponent<PlayerFusionSkills>();gameObject.AddComponent<FusionGameplayHUD>();}
        if (MageAudio.IsGameplay(gameObject.scene) && GetComponent<MagePlayerAudio>() == null) gameObject.AddComponent<MagePlayerAudio>();
        // Only a pending transition may supply this transient state; Editor hot reload
        // must not manufacture an empty inline-serialized snapshot for a fresh run.
        incoming = null;
        if (pending != null && gameObject.scene.path == destination && pending.school == MageSelectionState.Selected) incoming = pending;
        incomingCheckpoint = incoming != null ? pendingCheckpoint : null;
        DiscardPendingTransition();
        RunId = Guid.NewGuid().ToString("N");
    }
    private void Start()
    {
        if (endlessEntrancePrefab != null)
        {
            EndlessEntrance = Instantiate(endlessEntrancePrefab, endlessEntrancePosition, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(EndlessEntrance.gameObject, gameObject.scene);
            EndlessEntrance.BindExit(this);
        }
        InitializeCheckpoints();
        if (incoming == null) return;
        if (incomingCheckpoint != null && !ResolveCheckpointEquipment(incomingCheckpoint))
        { Debug.LogWarning("Checkpoint equipment is unavailable.", this); incoming = null; return; }
        if (!ValidateSnapshot(incoming, out string reason))
        { Debug.LogWarning("Run transition rejected: " + reason, this); incoming = null; return; }
        progression.TryPrepareRunRestore(incoming, out var restored);
        // Restore existing equipment through its public API; no new unlock rules here.
        var equipment = GetComponent<MageLoadoutController>();
        var cosmetics = GetComponent<PlayerCosmeticEquipment>();
        FinalGuardianDefeated = incoming.finalGuardianDefeated; EpicRewardCollected = incoming.epicRewardCollected;
        if (incoming.epicStaff && !equipment.RestoreEpicStaff(equipment.Specialization.staff))
            throw new InvalidOperationException("Could not restore the existing epic staff.");
        foreach (CosmeticSlot slot in Enum.GetValues(typeof(CosmeticSlot)))
        {
            var definition = slot == CosmeticSlot.Hat ? incoming.hat : incoming.shoulders;
            if (definition == null) cosmetics?.Unequip(slot);
            else if (cosmetics == null || !cosmetics.Equip(definition))
                throw new InvalidOperationException("Could not restore the existing cosmetic equipment.");
        }
        // Keep the established bareheaded base when no collectible hat is equipped.
        if (incoming.hat == null) cosmetics?.HideOriginalHat();
        progression.RestoreRun(incoming, restored); abilities.RestoreRun(incoming);
        GetComponent<PlayerFusionSkills>()?.RestoreRun(incoming);
        GetComponent<PlayerStamina>()?.RestoreRun(incoming.stamina, incoming.staminaRecovery, incoming.staminaExhausted);
        foreach (var key in incoming.explorationRewards) explorationRewards.Add(key);
        pendingExplorationExperience = incoming.pendingExplorationExperience; ExplorationCompletedAt = incoming.explorationCompletedAt;
        GetComponent<PlayerCombatHealth>().RestoreRun(incoming.healthHits, incoming.invulnerabilityRemaining);
        GetComponent<PlayerPotionInventory>()?.RestoreRun(incoming.healthPotions);
        GetComponent<PlayerSpellCaster>().RestoreRunCooldowns(incoming.Cooldown(SkillProgressionDefinition.Fire), incoming.Cooldown(SkillProgressionDefinition.Ice), incoming.Cooldown(SkillProgressionDefinition.Arcane));
        GetComponent<PlayerMagicShield>().RestoreRun(incoming.shieldHits, incoming.Cooldown(SkillProgressionDefinition.Shield));
        var skills = GetComponent<PlayerMageSkills>();
        for (int i = 0; i < skills.SlotCount; i++) skills.RestoreRunCooldown(i, incoming.Cooldown(skills.Definition(i).progression.skillId));
        GetComponent<UltimateAbilityController>().RestoreRunCooldown(incoming.ultimateCooldown);
        RunId = incoming.runId; ElapsedSeconds = incoming.elapsedSeconds;
        RestoredFromTransition = true; incoming = null;
        if (incomingCheckpoint != null) RestoreCheckpointWorld(incomingCheckpoint);
    }
    private void Update()
    {
        FlushExplorationExperience();
        if (!transitioning && !PlayerPauseMenu.BlocksGameplay && GetComponent<PlayerCombatHealth>()?.IsDead != true)
            ElapsedSeconds += Time.deltaTime;
    }
    public MageRunSnapshot Capture()
    {
        var equipment = GetComponent<MageLoadoutController>();
        var cosmetics = GetComponent<PlayerCosmeticEquipment>();
        var caster = GetComponent<PlayerSpellCaster>(); var shield = GetComponent<PlayerMagicShield>();
        var health = GetComponent<PlayerCombatHealth>(); var skills = GetComponent<PlayerMageSkills>();
        var stamina = GetComponent<PlayerStamina>();
        var claimed = new string[explorationRewards.Count]; explorationRewards.CopyTo(claimed); Array.Sort(claimed, StringComparer.Ordinal);
        var records = new List<MageRunSnapshot.Skill>();
        foreach (var definition in progression.Catalog)
        {
            string id = definition.skillId;
            float cooldown = id == SkillProgressionDefinition.Fire ? caster.BasicCooldownRemaining :
                id == SkillProgressionDefinition.Ice ? caster.IceCooldownRemaining :
                id == SkillProgressionDefinition.Arcane ? caster.ArcaneCooldownRemaining :
                id == SkillProgressionDefinition.Shield ? shield.CooldownRemaining : 0;
            for (int i = 0; i < skills.SlotCount; i++) if (skills.Definition(i).progression.skillId == id) cooldown = skills.CooldownRemaining(i);
            records.Add(new MageRunSnapshot.Skill { id = id, rank = progression.Rank(id), cooldown = cooldown });
        }
        var common = new string[PlayerAbilityLoadout.CommonSlotCount];
        for (int i = 0; i < common.Length; i++) common[i] = abilities.Common(i);
        return new MageRunSnapshot {
            runId = RunId, school = equipment.Specialization.school, elapsedSeconds = ElapsedSeconds,
            experience = progression.TotalExperience, talentPointsSpent = progression.TotalTalentPointsSpent,
            skills = records.ToArray(), primary = abilities.Primary, secondary = abilities.Secondary, common = common,
            talents = progression.CaptureTalents(),
            fusion=GetComponent<PlayerFusionSkills>()?.Equipped,
            fusionCooldowns=GetComponent<PlayerFusionSkills>()?.CaptureCooldowns()??Array.Empty<MageRunSnapshot.FusionCooldown>(),
            healthHits = health.RemainingHits, invulnerabilityRemaining = health.InvulnerabilityRemaining,
            healthPotions = GetComponent<PlayerPotionInventory>()?.HealthPotions ?? 0,
            shieldHits = shield.RemainingHits, epicStaff = equipment.HasEpicStaff,
            finalGuardianDefeated = FinalGuardianDefeated, epicRewardCollected = EpicRewardCollected,
            ultimateCooldown = GetComponent<UltimateAbilityController>().CooldownRemaining,
            hat = cosmetics?.Current(CosmeticSlot.Hat), shoulders = cosmetics?.Current(CosmeticSlot.Shoulders),
            stamina = stamina?.Current ?? SprintStaminaState.Maximum, staminaRecovery = stamina?.RecoveryRemaining ?? 0,
            staminaExhausted = stamina?.Exhausted ?? false, explorationRewards = claimed,
            pendingExplorationExperience = pendingExplorationExperience, explorationCompletedAt = ExplorationCompletedAt
        };
    }
    private static bool Duration(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0;
    public bool ValidateSnapshot(MageRunSnapshot snapshot, out string reason)
    {
        reason = "Estado de progressao invalido.";
        if (!progression.TryPrepareRunRestore(snapshot, out _)) return false;
        if(GetComponent<PlayerFusionSkills>() is PlayerFusionSkills fusion&&!fusion.ValidateSnapshot(snapshot))
        {reason="Estado das fusões inválido.";return false;}
        reason = "Stamina ou histórico de exploração inválido.";
        if (!SprintStaminaState.IsValid(snapshot.stamina, snapshot.staminaRecovery, snapshot.staminaExhausted) || snapshot.explorationRewards == null ||
            snapshot.pendingExplorationExperience < 0 || snapshot.pendingExplorationExperience > progression.MaximumExperience - snapshot.experience ||
            float.IsNaN(snapshot.explorationCompletedAt) || float.IsInfinity(snapshot.explorationCompletedAt) || snapshot.explorationCompletedAt < -1 || snapshot.explorationCompletedAt > snapshot.elapsedSeconds) return false;
        var rewardIds = new HashSet<string>();
        foreach (var key in snapshot.explorationRewards)
            if (string.IsNullOrWhiteSpace(key) || !rewardIds.Add(key) || !(key.StartsWith("enemy:", StringComparison.Ordinal) || key.StartsWith("encounter:", StringComparison.Ordinal))) return false;
        var equipment = GetComponent<MageLoadoutController>();
        if (equipment?.Specialization == null || snapshot.school != equipment.Specialization.school ||
            !Guid.TryParseExact(snapshot.runId, "N", out _) || !Duration(snapshot.elapsedSeconds) ||
            snapshot.Rank(equipment.Specialization.startingSpell.skillId) == 0) return false;
        reason = "Loadout invalido.";
        if (!PlayerAbilityLoadout.IsBasic(snapshot.primary) || snapshot.Rank(snapshot.primary) == 0 ||
            snapshot.common == null || snapshot.common.Length != PlayerAbilityLoadout.CommonSlotCount) return false;
        var ids = new HashSet<string>();
        if (snapshot.secondary != null &&
            (!PlayerAbilityLoadout.IsBasic(snapshot.secondary) || snapshot.secondary == snapshot.primary ||
             snapshot.Rank(snapshot.secondary) == 0 ||
             !progression.TryPrepareRunRestore(snapshot, out var secondaryProgress) || secondaryProgress.Level < PlayerAbilityLoadout.SecondaryUnlockLevel)) return false;
        foreach (string id in snapshot.common)
            if (id != null && (!PlayerAbilityLoadout.IsCommon(id) || snapshot.Rank(id) == 0 || !ids.Add(id))) return false;
        reason = "Vida, protecao ou recarga invalida.";
        int maximumShield = progression.Definition(SkillProgressionDefinition.Shield)?.At(snapshot.Rank(SkillProgressionDefinition.Shield))?.protectionHits ?? 0;
        if (snapshot.healthPotions < 0 || snapshot.healthHits <= 0 || snapshot.healthHits > GetComponent<PlayerCombatHealth>().MaximumHits ||
            snapshot.shieldHits < 0 || snapshot.shieldHits > maximumShield || snapshot.shieldHits > 0 && snapshot.Rank(SkillProgressionDefinition.Shield) == 0 ||
            !Duration(snapshot.invulnerabilityRemaining) || !Duration(snapshot.ultimateCooldown)) return false;
        foreach (var skill in snapshot.skills) if (!Duration(skill.cooldown)) return false;
        reason = "Equipamento invalido.";
        if (snapshot.epicStaff != snapshot.epicRewardCollected || snapshot.epicRewardCollected && !snapshot.finalGuardianDefeated ||
            snapshot.epicStaff && (equipment.Specialization.staff == null || equipment.Specialization.staff.ultimate == null) ||
            !progression.UsesTalentTree && snapshot.hat != null && snapshot.Rank("blink-step") == 0 ||
            !progression.UsesTalentTree && snapshot.shoulders != null && snapshot.Rank(SkillProgressionDefinition.Shield) == 0 ||
            snapshot.hat != null && snapshot.hat.slot != CosmeticSlot.Hat ||
            snapshot.shoulders != null && snapshot.shoulders.slot != CosmeticSlot.Shoulders) return false;
        reason = null; return true;
    }
    // No scene is loaded here. Future portals can preserve the character explicitly.
    // Ordinary reloads/restarts deliberately create a fresh run.
    public bool PrepareSceneTransition(string scenePath)
    {
        if (transitioning || string.IsNullOrEmpty(scenePath) || !scenePath.EndsWith(".unity", StringComparison.Ordinal) ||
            !abilities.CanEdit(out _)) return false;
        var snapshot = Capture();
        if (!ValidateSnapshot(snapshot, out _)) return false;
        pending = snapshot; destination = scenePath; return true;
    }
    public bool TryEnterArena(ExplorationSpawnPortal source)
    {
        if (source == null || source != EndlessEntrance || !source.CanInteract || !CanEnterEndless || transitioning) return false;
#if UNITY_EDITOR
        if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(ArenaScene) == null) return false;
#else
        if (!Application.CanStreamedLevelBeLoaded(ArenaScene)) return false;
#endif
        if (!PrepareSceneTransition(ArenaScene)) return false;
        transitioning = true;
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(ArenaScene, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(ArenaScene);
#endif
        return true;
    }
    public void RestartRun()
    {
        if (transitioning) return;
        MageCheckpointSave.Clear();
        LoadFresh(GetComponent<EndlessArenaController>() != null ? ExplorationScene : gameObject.scene.path);
    }
    public void ReturnToMenu() => LoadFresh("Assets/Scenes/MageMainMenu.unity");
    private void LoadFresh(string scenePath)
    {
        if (transitioning) return;
        transitioning = true; DiscardPendingTransition();
        GetComponent<PlayerPauseMenu>()?.SetPaused(false);
        Time.timeScale = 1; AudioListener.pause = false;
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scenePath);
#endif
    }
}

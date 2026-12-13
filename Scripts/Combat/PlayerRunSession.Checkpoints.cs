using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MagePlayground.Cosmetics;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public sealed partial class PlayerRunSession
{
    static MageCheckpointData pendingCheckpoint;
    MageCheckpointData incomingCheckpoint;
    readonly HashSet<string> defeatedBosses = new HashSet<string>();
    readonly List<EnemyHealth> checkpointBosses = new List<EnemyHealth>();
    bool checkpointRefreshPending;
    public bool RestoredFromCheckpoint { get; private set; }
    public float CheckpointNoticeUntil { get; private set; }
    string checkpointMessageKey;
    public string CheckpointMessage { get => checkpointMessageKey==null?null:RiftText.Resolve(checkpointMessageKey); private set => checkpointMessageKey=RiftText.SourceKey(value); }
    public bool HasCheckpoint => ReadOwnCheckpoint(out _);
    public bool CanRetryArena => GetComponent<EndlessArenaController>()?.Phase == EndlessArenaController.ArenaPhase.Finished &&
        ReadOwnCheckpoint(out var saved) && saved.scene == ArenaScene;

    internal static string CheckpointObjectId(Transform node)
    {
        var parts = new List<string>();
        // Authored hierarchy names remain stable when earlier enemies are destroyed.
        while (node != null) { parts.Add(node.name.Replace("%", "%25").Replace("/", "%2F")); node = node.parent; }
        parts.Reverse(); return string.Join("/", parts);
    }
    IEnumerable<T> SceneComponents<T>() where T : Component => gameObject.scene.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<T>(true));
    void InitializeCheckpoints()
    {
        if (gameObject.scene.path != ExplorationScene) return;
        foreach (var boss in SceneComponents<EnemyHealth>().Where(enemy => enemy.IsBoss))
        { checkpointBosses.Add(boss); boss.Died += SaveBossCheckpoint; }
    }
    void OnDestroy()
    {
        foreach (var boss in checkpointBosses) if (boss != null) boss.Died -= SaveBossCheckpoint;
    }
    void SaveBossCheckpoint(EnemyHealth boss)
    {
        if (boss == null || !boss.IsDead || GetComponent<PlayerCombatHealth>().IsDead ||
            !defeatedBosses.Add(CheckpointObjectId(boss.transform)) || defeatedBosses.Count > 2) return;
        // Save immediately, including simultaneous player/boss deaths. Refresh next frame
        // after encounter-clear XP and rewards have finished settling.
        SaveCheckpoint();
        if (!checkpointRefreshPending) StartCoroutine(RefreshBossCheckpoint());
    }
    IEnumerator RefreshBossCheckpoint()
    {
        checkpointRefreshPending = true; yield return null;
        checkpointRefreshPending = false;
        if (!transitioning && !GetComponent<PlayerCombatHealth>().IsDead && defeatedBosses.Count <= 2) SaveCheckpoint();
    }
    void SaveCheckpoint(long pendingArenaExperience = 0)
    {
        var state = Capture();
        state.experience += Math.Min(pendingArenaExperience, Math.Max(0, progression.MaximumExperience - state.experience));
        state.healthHits = GetComponent<PlayerCombatHealth>().MaximumHits;
        state.invulnerabilityRemaining = 2;
        state.stamina = SprintStaminaState.Maximum; state.staminaRecovery = 0; state.staminaExhausted = false;
        state.ultimateCooldown = 0;
        foreach (var skill in state.skills) skill.cooldown = 0;
        foreach (var fusion in state.fusionCooldowns) fusion.remaining = 0;
        if (!ValidateSnapshot(state, out var reason)) { Debug.LogWarning("Checkpoint rejected: " + reason, this); return; }
        var saved = new MageCheckpointData {
            state = state, scene = gameObject.scene.path, position = transform.position, yaw = transform.eulerAngles.y,
            timeOfDay = MageWorldTimeState.CurrentRun, hat = state.hat != null ? state.hat.name : null,
            shoulders = state.shoulders != null ? state.shoulders.name : null,
            defeatedBosses = defeatedBosses.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            collectedEquipment = SceneComponents<CosmeticEquipmentPickup>().Where(pickup => pickup.IsCollected)
                .Select(pickup => CheckpointObjectId(pickup.transform)).ToArray(),
            groundPotions = SceneComponents<HealthPotionPickup>().Where(pickup => pickup.isActiveAndEnabled && !pickup.Collected)
                .Select(pickup => pickup.transform.position).ToArray()
        };
        if (saved.scene == ArenaScene && ReadOwnCheckpoint(out var arenaEntry) && arenaEntry.scene == ArenaScene)
        {
            // Retry the encounter from its entrance, retaining the latest character progress.
            saved.position = arenaEntry.position; saved.yaw = arenaEntry.yaw;
        }
        if (gameObject.scene.path == ExplorationScene && NavMesh.SamplePosition(saved.position, out var floor, 3, NavMesh.AllAreas))
        {
            var capsule = GetComponent<CharacterController>();
            float rootHeight = (capsule.height * .5f - capsule.center.y) * transform.lossyScale.y + capsule.skinWidth * .25f;
            saved.position = floor.position + Vector3.up * rootHeight;
        }
        // Capture() produces a detached snapshot: removing asset references cannot change live equipment.
        state.hat = null; state.shoulders = null;
        MageCheckpointSave.Write(saved);
        Notice(gameObject.scene.path == ArenaScene ? RiftText.Get("gameplay.arena_progress_saved") : RiftText.Get("gameplay.checkpoint_saved_boss_defeated"));
    }
    internal void SaveArenaEntryCheckpoint()
    {
        if (!RestoredFromCheckpoint && CanEnterEndless && gameObject.scene.path == ArenaScene) SaveCheckpoint();
    }
    internal void SaveArenaProgressCheckpoint(long pendingExperience)
    {
        if (CanEnterEndless && gameObject.scene.path == ArenaScene) SaveCheckpoint(pendingExperience);
    }
    bool ResolveCheckpointEquipment(MageCheckpointData saved)
    {
        var specialization = GetComponent<MageLoadoutController>().Specialization;
        var definitions = SceneComponents<CosmeticEquipmentPickup>().Select(pickup => pickup.Equipment)
            .Concat(new[]{specialization.hat, specialization.shoulders})
            .Where(definition => definition != null).Select(definition => definition.ForSchool(saved.state.school))
            .Distinct().ToArray();
        saved.state.hat = string.IsNullOrEmpty(saved.hat) ? null : definitions.FirstOrDefault(d => d.name == saved.hat && d.slot == CosmeticSlot.Hat);
        saved.state.shoulders = string.IsNullOrEmpty(saved.shoulders) ? null : definitions.FirstOrDefault(d => d.name == saved.shoulders && d.slot == CosmeticSlot.Shoulders);
        return (string.IsNullOrEmpty(saved.hat) || saved.state.hat != null) && (string.IsNullOrEmpty(saved.shoulders) || saved.state.shoulders != null);
    }
    void RestoreCheckpointWorld(MageCheckpointData saved)
    {
        foreach (var id in saved.defeatedBosses) defeatedBosses.Add(id);
        foreach (var boss in checkpointBosses)
            if (defeatedBosses.Contains(CheckpointObjectId(boss.transform))) boss.gameObject.SetActive(false);
        foreach (var encounter in SceneComponents<MagePlaygroundEncounterBindings>()) encounter.RestoreCheckpoint(this);
        foreach (var pickup in SceneComponents<CosmeticEquipmentPickup>())
            if (Array.IndexOf(saved.collectedEquipment, CheckpointObjectId(pickup.transform)) >= 0) pickup.RestoreCollected();
        foreach (var rewards in SceneComponents<BossRewardController>()) rewards.RestoreCheckpoint(this);
        var potions = GetComponent<PlayerPotionInventory>();
        foreach (var point in saved.groundPotions) potions?.RestoreGroundDrop(point);
        var controller = GetComponent<CharacterController>(); bool wasEnabled = controller != null && controller.enabled;
        if (controller != null) controller.enabled = false;
        transform.SetPositionAndRotation(saved.position, Quaternion.Euler(0, saved.yaw, 0));
        if (controller != null) controller.enabled = wasEnabled;
        Camera.main?.GetComponent<ThirdPersonOrbitCamera>()?.RefreshAfterTeleport();
        Camera.main?.GetComponent<ScrollWheelCameraZoom>()?.RefreshAfterTeleport();
        GetComponentInChildren<MageCapeSimulation>()?.ResetSimulation();
        Physics.SyncTransforms(); RestoredFromCheckpoint = true;
        Notice(RiftText.Get("gameplay.checkpoint_restored"));
    }
    void Notice(string message)
    {
        CheckpointMessage=message;CheckpointNoticeUntil=Time.unscaledTime+4;
        MageAudio.UI(MageSound.Checkpoint);
    }
    bool ReadOwnCheckpoint(out MageCheckpointData saved) => MageCheckpointSave.TryRead(out saved) &&
        saved.state.runId == RunId && saved.state.school == MageSelectionState.Selected;
    public void RespawnAfterDeath()
    {
        if (transitioning || !GetComponent<PlayerCombatHealth>().IsDead) return;
        if (ReadOwnCheckpoint(out var saved) && saved.scene == ExplorationScene) { transitioning = true; LoadCheckpoint(saved); return; }
        RestartRun();
    }
    public bool RetryArena()
    {
        if (transitioning || !CanRetryArena || !ReadOwnCheckpoint(out var saved)) return false;
        transitioning = true; LoadCheckpoint(saved); return true;
    }
    public static bool ContinueSavedGame()
    {
        if (!MageCheckpointSave.TryRead(out var saved)) return false;
        LoadCheckpoint(saved); return true;
    }
    static void LoadCheckpoint(MageCheckpointData saved)
    {
        MageSelectionState.Select(saved.state.school); MageWorldTimeState.RestoreRun(saved.timeOfDay);
        pending = saved.state; destination = saved.scene; pendingCheckpoint = saved;
        Time.timeScale = 1; AudioListener.pause = false;
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(saved.scene, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(saved.scene);
#endif
    }
}

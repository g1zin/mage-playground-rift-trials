using System;
using UnityEngine;

// Explicit opt-in on the gameplay player. Study scenes keep their original controls/rules.
[DefaultExecutionOrder(-250)]
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerSkillProgression))]
public sealed class PlayerAbilityLoadout : MonoBehaviour
{
    public const int CommonSlotCount = 3;
    [SerializeField, Min(0f)] private float combatExitDelay = 3f;
    [SerializeField] private SkillProgressionDefinition startingAuxiliary;
    [SerializeField] private SkillProgressionDefinition startingSecondaryAuxiliary;
    private readonly string[] common = new string[CommonSlotCount];
    private PlayerSkillProgression progression;
    private PlayerSpellCaster caster;
    private PlayerMageSkills skills;
    private PlayerMagicShield shield;
    private PlayerCombatHealth health;
    private float combatUntil;
    public string Primary { get; private set; }
    public const int SecondaryUnlockLevel = 10;
    private string secondary;
    public string Secondary { get => string.IsNullOrEmpty(secondary) ? null : secondary; private set => secondary = value; }
    public bool SecondaryUnlocked => progression != null && progression.Level >= SecondaryUnlockLevel;
    public bool HasSecondary => SecondaryUnlocked && IsBasic(Secondary) && progression.Rank(Secondary) > 0;
    public event Action Changed;
    public UltimateAbilityData Ultimate => GetComponent<UltimateAbilityController>()?.Definition;
    public bool UltimateAvailable => GetComponent<MageLoadoutController>()?.HasEquippedEpicStaff == true &&
        GetComponent<UltimateAbilityController>()?.IsUnlocked == true;

    public static bool IsBasic(string id) => id == SkillProgressionDefinition.Fire ||
        id == SkillProgressionDefinition.Ice || id == SkillProgressionDefinition.Arcane;
    public static bool IsDefensive(string id) => id == SkillProgressionDefinition.Shield || id == "blink-step";
    public static bool IsCommon(string id) =>
        id == "stone-wall" || id == "wind-gust" || id == "grasping-roots" || MageNewMagicContent.IsNewId(id);
    public string Common(int slot) => slot >= 0 && slot < CommonSlotCount ? common[slot] : null;
    public int CommonSlot(string id) => string.IsNullOrEmpty(id) ? -1 : Array.IndexOf(common, id);
    public bool IsEquipped(string id) => !string.IsNullOrEmpty(id) && (IsDefensive(id) && progression.Rank(id) > 0 ||
        Primary == id || HasSecondary && Secondary == id || CommonSlot(id) >= 0);
    // Optional component: callers without it retain legacy behavior.
    public static bool Allows(GameObject player, string id) => player.GetComponent<PlayerAbilityLoadout>() is not PlayerAbilityLoadout loadout || loadout.IsEquipped(id);

    private void Awake()
    {
        progression = GetComponent<PlayerSkillProgression>();
        Secondary = null;
        caster = GetComponent<PlayerSpellCaster>(); skills = GetComponent<PlayerMageSkills>();
        shield = GetComponent<PlayerMagicShield>(); health = GetComponent<PlayerCombatHealth>();
        string initial = GetComponent<MageLoadoutController>()?.Specialization?.startingSpell?.skillId;
        if (IsBasic(initial) && progression.Rank(initial) > 0) Primary = initial;
        else foreach (var definition in progression.Catalog)
            if (definition != null && IsBasic(definition.skillId) && progression.Rank(definition.skillId) > 0)
            { Primary = definition.skillId; break; }
        EquipStartingAuxiliary(startingAuxiliary, 0);
        EquipStartingAuxiliary(startingSecondaryAuxiliary, 1);
    }

    private void EquipStartingAuxiliary(SkillProgressionDefinition definition, int slot)
    {
        if (definition == null || !IsCommon(definition.skillId) || CommonSlot(definition.skillId) >= 0 ||
            progression.Definition(definition.skillId) != definition) return;
        if (progression.Rank(definition.skillId) == 0) progression.UnlockStartingSkill(definition);
        if (progression.Rank(definition.skillId) > 0) common[slot] = definition.skillId;
    }

    private void OnEnable()
    {
        if (caster != null) { caster.CastStarted += MarkCombat; caster.IceCastStarted += MarkCombat; }
        if (skills != null) skills.CastStarted += SkillStarted;
        if (shield != null) { shield.CastStarted += MarkCombat; shield.Absorbed += MarkCombat; }
        if (health != null) health.Damaged += MarkCombat;
    }
    private void OnDisable()
    {
        if (caster != null) { caster.CastStarted -= MarkCombat; caster.IceCastStarted -= MarkCombat; }
        if (skills != null) skills.CastStarted -= SkillStarted;
        if (shield != null) { shield.CastStarted -= MarkCombat; shield.Absorbed -= MarkCombat; }
        if (health != null) health.Damaged -= MarkCombat;
    }
    private void SkillStarted(MageSkillType _) => MarkCombat();
    private void MarkCombat() => combatUntil = Time.time + combatExitDelay;
    internal void NotifyFusionCast()=>MarkCombat();
    private bool Busy => GetComponent<ThirdPersonPlayerController>()?.IsRolling == true || caster != null && caster.IsCasting || skills != null && skills.IsBusy ||
        shield != null && (shield.IsCasting || shield.IsRaised) || GetComponent<MageUltimateEffect>()?.IsBusy == true || GetComponent<PlayerFusionSkills>()?.HasActiveEffect==true;
    private void Update() { if (Busy) MarkCombat(); }

    public bool CanEdit(out string reason) => CanEdit(false, out reason);
    public bool CanEditFromMenu(out string reason) => CanEdit(true, out reason);
    private bool CanEdit(bool fromMenu, out string reason)
    {
        reason = null;
        if (!isActiveAndEnabled || health != null && health.IsDead)
            reason = RiftText.Get("gameplay.character_unavailable");
        else if (fromMenu && GetComponent<PlayerPauseMenu>()?.CanManageBuild != true)
            reason = RiftText.Get("gameplay.open_the_menu_outside_combat_to_change_your_build");
        else if (!fromMenu && (PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0f))
            reason = RiftText.Get("gameplay.resume_the_game_before_changing_your_loadout");
        else if (Busy) reason = RiftText.Get("gameplay.finish_casting_aiming_or_guarding_before_swapping");
        else if (GetComponent<EndlessArenaController>() is EndlessArenaController arena && !arena.CanManageBuild)
            reason = RiftText.Get("gameplay.complete_the_wave_before_changing_your_build");
        else if (Time.time < combatUntil) reason = RiftText.Get("gameplay.wait_3_seconds_without_fighting");
        else
        {
            // Evaluate only when a caller asks to edit; no per-frame world scans.
            foreach (var encounter in FindObjectsByType<MagePlaygroundEncounterBindings>(FindObjectsSortMode.None))
            {
                if (encounter.gameObject.scene != gameObject.scene || !encounter.isActiveAndEnabled) continue;
                Vector3 delta = transform.position - encounter.transform.position; delta.y = 0;
                if (delta.sqrMagnitude > encounter.TerritoryRadius * encounter.TerritoryRadius) continue;
                if (encounter.UsesPortals && !encounter.IsCleared)
                { reason = RiftText.Get("gameplay.leave_the_active_rift_or_complete_the_encounter_before_swapping"); return false; }
                foreach (var enemy in encounter.Members)
                    if (enemy != null && enemy.isActiveAndEnabled && !enemy.IsDead)
                    { reason = RiftText.Get("gameplay.leave_the_encounter_or_defeat_the_enemies_before_swapping"); return false; }
            }
            foreach (var enemy in FindObjectsByType<CombatEnemyBrain>(FindObjectsSortMode.None))
                if (enemy.gameObject.scene == gameObject.scene && enemy.isActiveAndEnabled &&
                    enemy.GetComponent<EnemyHealth>()?.IsDead == false && (enemy.IsAlerted || enemy.IsWindingUp) &&
                    (enemy.transform.position - transform.position).sqrMagnitude <= 30f * 30f)
                { reason = RiftText.Get("gameplay.an_enemy_is_fighting_nearby"); return false; }
        }
        return reason == null;
    }

    public bool TryEquipPrimary(string id) => TryEquipPrimary(id, false);
    public bool TryEquipPrimaryFromMenu(string id) => TryEquipPrimary(id, true);
    private bool TryEquipPrimary(string id, bool fromMenu)
    {
        if (!IsBasic(id) || progression.Rank(id) == 0 || !CanEdit(fromMenu, out _) || Primary == id) return false;
        if (Secondary == id) Secondary = Primary;
        Primary = id; Changed?.Invoke(); return true;
    }

    public bool TryEquipSecondary(string id) => TryEquipSecondary(id, false);
    public bool TryEquipSecondaryFromMenu(string id) => TryEquipSecondary(id, true);
    private bool TryEquipSecondary(string id, bool fromMenu)
    {
        if (!SecondaryUnlocked || !CanEdit(fromMenu, out _)) return false;
        if (string.IsNullOrEmpty(id)) id = null;
        if (id != null && (!IsBasic(id) || progression.Rank(id) == 0 || id == Primary)) return false;
        if (Secondary == id) return false;
        Secondary = id; Changed?.Invoke(); return true;
    }

    // An already equipped common skill exchanges positions with the destination slot.
    // Null clears a slot. Learned ranks and executor-owned cooldowns are never changed.
    public bool TryEquipCommon(int slot, string id) => TryEquipCommon(slot, id, false);
    public bool TryEquipCommonFromMenu(int slot, string id) => TryEquipCommon(slot, id, true);
    private bool TryEquipCommon(int slot, string id, bool fromMenu)
    {
        if (slot < 0 || slot >= CommonSlotCount || !CanEdit(fromMenu, out _)) return false;
        if (string.IsNullOrEmpty(id)) id = null;
        if (id != null && (!IsCommon(id) || progression.Rank(id) == 0)) return false;
        if (common[slot] == id) return false;
        int previous = CommonSlot(id);
        string displaced = common[slot];
        if (previous >= 0) common[previous] = displaced;
        common[slot] = id;
        if (displaced == SkillProgressionDefinition.Shield && !IsEquipped(displaced)) shield?.Dismiss();
        Changed?.Invoke(); return true;
    }

    internal void RestoreRun(MageRunSnapshot snapshot)
    {
        Primary = snapshot.primary;
        Secondary = snapshot.secondary;
        Array.Copy(snapshot.common, common, CommonSlotCount);
        combatUntil = 0f; Changed?.Invoke();
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Reuses the authored roster and territory. Portal mode is opt-in; study scenes retain legacy activation.
[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public sealed class MagePlaygroundEncounterBindings : MonoBehaviour
{
    [SerializeField] private PlayerCombatHealth player;
    [SerializeField] private EnemyHealth[] members = Array.Empty<EnemyHealth>();
    [SerializeField] private SkillScrollPickup[] afterDefeat = Array.Empty<SkillScrollPickup>();
    [SerializeField] private MagePlayground.Cosmetics.CosmeticEquipmentPickup[] equipmentAfterDefeat = Array.Empty<MagePlayground.Cosmetics.CosmeticEquipmentPickup>();
    [SerializeField, Min(1)] private float territoryRadius = 14;
    [Header("Finite exploration portal (optional)")]
    [SerializeField] private ExplorationSpawnPortal portalPrefab;
    [SerializeField] private string encounterId;
    [SerializeField, Min(0)] private float firstSpawnDelay = .25f;
    [SerializeField, Min(.1f)] private float spawnInterval = .75f;
    [SerializeField, Min(0)] private int groundExperience = 60, flyingExperience = 75, bossExperience = 180, clearExperience = 75;
    private bool[] spawned, defeated;
    private Action<EnemyHealth>[] deathListeners;
    private PlayerRunSession run;
    private ExplorationSpawnPortal[] portals;
    private int spawnCursor;
    private float nextSpawnAt;
    private bool missingReported;
    public bool UsesPortals => portalPrefab != null;
    public bool HasStarted { get; private set; }
    public bool HasPendingSpawns => UsesPortals && HasStarted && spawnCursor < members.Length;
    public bool HasSpawned(int index) => spawned != null && index >= 0 && index < spawned.Length && spawned[index];
    public string EncounterId => encounterId;
    public int SpawnedCount => spawnCursor;
    public int BlockedSpawnIndex { get; private set; } = -1;
    public ExplorationSpawnPortal[] Portals => portals;
    private Vector3[] homes;
    private CombatEnemyBrain[] brains;
    private NavMeshAgent[] agents;
    private float[] returnSpeeds;
    private float[] combatStoppingDistances;
    private bool[] provoked;
    private Action<Transform>[] attackListeners;
    private static readonly List<MagePlaygroundEncounterBindings> activeEncounters = new List<MagePlaygroundEncounterBindings>();
    private float nextReturnPath;
    public bool IsCleared { get; private set; }
    public bool PlayerInside { get; private set; }
    public EnemyHealth[] Members => members;
    public SkillScrollPickup[] Rewards => afterDefeat;
    public MagePlayground.Cosmetics.CosmeticEquipmentPickup[] EquipmentRewards => equipmentAfterDefeat;
    public float TerritoryRadius => territoryRadius;

    private void OnEnable() { if (!activeEncounters.Contains(this)) activeEncounters.Add(this); }
    private void OnDisable() { activeEncounters.Remove(this); }
    private void OnDestroy()
    {
        if (attackListeners == null) return;
        for (int i = 0; i < members.Length; i++)
            if (members[i] != null)
            {
                members[i].Attacked -= attackListeners[i];
                if (deathListeners != null) members[i].Died -= deathListeners[i];
            }
    }

    private void Provoke(int index, Transform source)
    {
        if (!isActiveAndEnabled || homes == null || members[index] == null || members[index].IsDead || source == null) return;
        var attacker = source.GetComponentInParent<PlayerCombatHealth>();
        if (attacker != player || player.IsDead || !player.isActiveAndEnabled) return;
        provoked[index] = true;
        brains[index].enabled = true;
        brains[index].AlertToAttack(source);
    }

    // Called with the actual swept projectile segment, shortened at its first solid impact.
    // Only this scene's registered encounters participate; cover still blocks awareness.
    public static void AlertProjectilePass(Vector3 from, Vector3 to, float radius, Transform source)
    {
        if (source == null || PlayerPauseMenu.BlocksGameplay) return;
        Vector3 segment = to - from;
        float lengthSquared = segment.sqrMagnitude;
        foreach (var encounter in activeEncounters)
        {
            if (encounter.homes == null) continue;
            for (int i = 0; i < encounter.members.Length; i++)
            {
                var enemy = encounter.members[i];
                if (enemy == null || enemy.IsDead) continue;
                float t = lengthSquared > 0.000001f ? Mathf.Clamp01(Vector3.Dot(enemy.DamagePoint - from, segment) / lengthSquared) : 0;
                Vector3 closest = from + segment * t;
                if ((enemy.DamagePoint - closest).sqrMagnitude > (2.5f + radius) * (2.5f + radius)) continue;
                if (CombatPhysics.Visible(closest, enemy.DamagePoint, source, enemy.transform)) encounter.Provoke(i, source);
            }
        }
    }

    private void Start()
    {
        if (player == null || members.Length == 0 || Array.Exists(members, e => e == null || e.GetComponent<CombatEnemyBrain>() == null))
        {
            Debug.LogError("Assign the scene player and existing enemies to the encounter bindings.", this);
            enabled = false;
            return;
        }
        homes = new Vector3[members.Length];
        brains = new CombatEnemyBrain[members.Length];
        agents = new NavMeshAgent[members.Length];
        returnSpeeds = new float[members.Length];
        combatStoppingDistances = new float[members.Length];
        provoked = new bool[members.Length];
        attackListeners = new Action<Transform>[members.Length];
        run = player.GetComponent<PlayerRunSession>();
        spawned = new bool[members.Length]; defeated = new bool[members.Length];
        deathListeners = new Action<EnemyHealth>[members.Length];
        portals = UsesPortals ? new ExplorationSpawnPortal[members.Length] : Array.Empty<ExplorationSpawnPortal>();
        if (UsesPortals && (run == null || string.IsNullOrWhiteSpace(encounterId)))
        { Debug.LogError("Portal encounter requires its final-gameplay run and unique encounter ID.", this); enabled = false; return; }
        for (int i = 0; i < members.Length; i++)
        {
            homes[i] = members[i].transform.position;
            brains[i] = members[i].GetComponent<CombatEnemyBrain>();
            int index = i;
            attackListeners[i] = source => Provoke(index, source);
            members[i].Attacked += attackListeners[i];
            deathListeners[i] = dead => MemberDied(index, dead);
            members[i].Died += deathListeners[i];
            agents[i] = members[i].GetComponent<NavMeshAgent>();
            if (agents[i] != null)
            {
                returnSpeeds[i] = agents[i].speed;
                combatStoppingDistances[i] = agents[i].stoppingDistance;
            }
            if (UsesPortals)
            {
                Vector3 floor = homes[i];
                if (NavMesh.SamplePosition(floor, out var hit, 4f, NavMesh.AllAreas)) floor = hit.position;
                portals[i] = Instantiate(portalPrefab, floor, Quaternion.identity, transform);
                portals[i].Bind(this, i);
                members[i].gameObject.SetActive(false);
            }
        }
        foreach (var reward in afterDefeat)
            if (reward != null) reward.gameObject.SetActive(false);
        foreach (var reward in equipmentAfterDefeat)
            if (reward != null) reward.gameObject.SetActive(false);
        HasStarted = !UsesPortals;
        if (run != null && run.RestoredFromCheckpoint) RestoreCheckpoint(run);
    }

    public bool TryBeginPortalEncounter()
    {
        if (!UsesPortals || !isActiveAndEnabled || homes == null || HasStarted || IsCleared ||
            PlayerPauseMenu.BlocksGameplay || player == null || player.IsDead || !player.isActiveAndEnabled) return false;
        HasStarted = true; nextSpawnAt = Time.time + firstSpawnDelay; return true;
    }
    private void MemberDied(int index, EnemyHealth dead)
    {
        if (!UsesPortals || dead != members[index] || defeated[index]) return;
        defeated[index] = true;
        int xp = dead.IsBoss ? bossExperience : brains[index].IsGroundEnemy ? groundExperience : flyingExperience;
        run.AwardExplorationReward("enemy:" + encounterId + ":" + index, xp);
    }
    internal void RestoreCheckpoint(PlayerRunSession restored)
    {
        if (!UsesPortals || run != restored || defeated == null) return;
        for (int i = 0; i < members.Length; i++)
        {
            if (!run.HasExplorationReward("enemy:" + encounterId + ":" + i)) continue;
            defeated[i] = true; spawned[i] = true;
            if (members[i] != null) members[i].gameObject.SetActive(false);
            HasStarted = true;
        }
        if (run.HasExplorationReward("encounter:" + encounterId)) HasStarted = true;
    }
    private void AdvanceSpawns()
    {
        while (spawnCursor < members.Length && run.HasExplorationReward("enemy:" + encounterId + ":" + spawnCursor))
        { defeated[spawnCursor] = true; spawned[spawnCursor] = true; spawnCursor++; }
        // Warm up presentation ahead of the existing deadline; do not delay the spawn.
        if (spawnCursor < members.Length && Time.time < nextSpawnAt && nextSpawnAt-Time.time <= MagePortalVfx.SpawnLeadTime &&
            !player.IsDead && player.isActiveAndEnabled && members[spawnCursor] != null &&
            (members[spawnCursor].transform.position-player.transform.position).sqrMagnitude >= 4f)
            portals[spawnCursor]?.PrepareSpawn();
        if (spawnCursor >= members.Length || Time.time < nextSpawnAt || player.IsDead || !player.isActiveAndEnabled) return;
        var enemy = members[spawnCursor];
        if (enemy == null)
        {
            if (!missingReported) { missingReported = true; Debug.LogWarning("Portal member removed without death; completion withheld.", this); }
            return;
        }
        if ((enemy.transform.position - player.transform.position).sqrMagnitude < 4f)
        { BlockedSpawnIndex = spawnCursor; nextSpawnAt = Time.time + .1f; return; }
        BlockedSpawnIndex = -1;
        enemy.gameObject.SetActive(true); spawned[spawnCursor] = true;
        portals[spawnCursor]?.NotifySpawn(enemy);
        spawnCursor++; nextSpawnAt = Time.time + Mathf.Max(.1f, spawnInterval);
    }

    private void Update()
    {
        if (homes == null || PlayerPauseMenu.BlocksGameplay) return;
        Vector3 distance = player.transform.position - transform.position;
        distance.y = 0;
        PlayerInside = player.isActiveAndEnabled && !player.IsDead && distance.sqrMagnitude <= territoryRadius * territoryRadius;
        if (UsesPortals)
        {
            if (!HasStarted && PlayerInside) TryBeginPortalEncounter();
            if (!HasStarted && run.HasExplorationReward("encounter:" + encounterId)) HasStarted = true;
            if (HasStarted) AdvanceSpawns();
        }
        bool alive = false;
        bool updatePath = Time.time >= nextReturnPath;
        if (updatePath) nextReturnPath = Time.time + 0.3f;
        for (int i = 0; i < members.Length; i++)
        {
            if (UsesPortals && defeated[i]) continue;
            if (members[i] == null || members[i].IsDead) continue;
            alive = true;
            if (UsesPortals && !spawned[i]) continue;
            if (player.IsDead || !player.isActiveAndEnabled) provoked[i] = false;
            // A direct hit or nearby hostile projectile overrides passive territory gating.
            if (members[i].IsBoss && !player.IsDead && player.isActiveAndEnabled && (PlayerInside || brains[i].IsRetaliating)) provoked[i] = true;
            bool engaged = PlayerInside || provoked[i] || brains[i].IsDistracted;
            if (brains[i].enabled != engaged) brains[i].enabled = engaged;
            if (agents[i] != null) agents[i].stoppingDistance = engaged ? combatStoppingDistances[i] : 0.2f;
            if (engaged) continue;
            var control = members[i].GetComponent<EnemyControlStatus>();
            float multiplier = control != null ? control.MovementMultiplier : 1;
            if (agents[i] != null && agents[i].enabled && agents[i].isOnNavMesh)
            {
                agents[i].speed = returnSpeeds[i] * multiplier;
                bool home = Vector3.Distance(members[i].transform.position, homes[i]) < 0.4f;
                agents[i].isStopped = home || multiplier <= 0;
                if (!agents[i].isStopped && updatePath) agents[i].SetDestination(homes[i]);
            }
            else if (!brains[i].IsGroundEnemy && multiplier > 0)
            {
                // Reuse the existing solid-hull sweep for hovering enemies.
                brains[i].TryDisplace(Vector3.ClampMagnitude(homes[i] - members[i].transform.position, 2.3f * multiplier * Time.deltaTime));
            }
        }
        bool complete = UsesPortals ? HasStarted && spawnCursor == members.Length && Array.TrueForAll(defeated, value => value) : !alive;
        if (complete && !IsCleared)
        {
            IsCleared = true;
            if (UsesPortals) run.AwardExplorationReward("encounter:" + encounterId, clearExperience);
            foreach (var reward in afterDefeat)
                if (reward != null) reward.gameObject.SetActive(true);
            foreach (var reward in equipmentAfterDefeat)
                if (reward != null && !reward.IsCollected) reward.gameObject.SetActive(true);
        }
    }
}

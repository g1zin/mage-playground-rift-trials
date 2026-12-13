using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(200)]
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerRunSession))]
public sealed class EndlessArenaController : MonoBehaviour
{
    public enum ArenaPhase { EntryRequired, Preparing, Fighting, Finished }
    [SerializeField] private EnemyHealth crawlerPrefab, sentinelPrefab, elitePrefab;
    [SerializeField] private ExplorationSpawnPortal portalPrefab;
    [SerializeField] private Vector3[] origins = { new Vector3(-11,0,0), new Vector3(11,0,0), new Vector3(0,0,11), new Vector3(0,0,-11) };
    [SerializeField] private Vector2 playableHalfExtents = new Vector2(19.4f,18.4f);
    [SerializeField, Min(0)] private float maximumBlinkHeight = 3.25f;
    [SerializeField, Min(1)] private float preparationSeconds = 6f;
    [SerializeField, Min(.1f)] private float spawnInterval = .7f;
    private readonly Dictionary<EnemyHealth, int> living = new Dictionary<EnemyHealth, int>();
    private PlayerRunSession run;
    private PlayerCombatHealth health;
    private PlayerSkillProgression progression;
    private EndlessWavePlan plan;
    private ExplorationSpawnPortal[] portals;
    private Transform enemies;
    private int released, originCursor,livingBosses;
    private string waveTheme;
    private float nextSpawnAt, readyAt;
    private long pendingExperience;
    private bool nextRequested, missingReported, finishRequested;
    private long bestScore;
    private int bestWave;
    public ArenaPhase Phase { get; private set; }
    public int Wave { get; private set; }
    public int CompletedWaves { get; private set; }
    public int Kills { get; private set; }
    public int LivingCount => living.Count;
    public int LivingBossCount=>livingBosses;
    public int AliveLimit=>plan?.AliveLimit??EndlessWavePlan.ConcurrentLimit(Wave);
    public float WaveHealthMultiplier=>plan?.HealthMultiplier??1;
    public int RemainingSpawns => plan == null ? 0 : plan.Count - released;
    public int WaveQuota => plan?.Count ?? 0;
    public float ElapsedSeconds { get; private set; }
    public float PreparationRemaining => Phase == ArenaPhase.Preparing ? Mathf.Max(0, readyAt - Time.time) : 0;
    public bool CanManageBuild => Phase == ArenaPhase.Preparing;
    public bool VoluntaryExit { get; private set; }
    public long Score => (long)CompletedWaves * 500 + (long)Kills * 100;
    public long BestScore => bestScore;
    public int BestWave => bestWave;
    public double MaximumSpawnMilliseconds { get; private set; }
    public int SpawnSamples { get; private set; }
    public IEnumerable<EnemyHealth> LivingEnemies => living.Keys;
    public bool AllowsBlinkDestination(Vector3 ground) => Mathf.Abs(ground.x) < playableHalfExtents.x && Mathf.Abs(ground.z) < playableHalfExtents.y && ground.y >= -.1f && ground.y <= maximumBlinkHeight;
    public string HudStatus => Phase == ArenaPhase.EntryRequired ? RiftText.Get("gameplay.arena_enter_through_the_portal") :
        Phase == ArenaPhase.Finished ? RiftText.Get("gameplay.arena_run_ended") :
        RiftText.Get("gameplay.wave") + Wave + " / " + RiftText.Resolve(waveTheme) + "\n" +
        (Phase == ArenaPhase.Preparing ? RiftText.Get("gameplay.next_in") + Mathf.CeilToInt(PreparationRemaining) + RiftText.Get("gameplay.s_up_to")+AliveLimit+RiftText.Get("gameplay.enemies") : RiftText.Get("gameplay.alive")+LivingCount+"/"+AliveLimit+RiftText.Get("gameplay.remaining")+RemainingSpawns);

    private void Start()
    {
        run = GetComponent<PlayerRunSession>(); health = GetComponent<PlayerCombatHealth>(); progression = GetComponent<PlayerSkillProgression>();
        long.TryParse(PlayerPrefs.GetString("MageArena.Record.Score", "0"), NumberStyles.Integer, CultureInfo.InvariantCulture, out bestScore);
        bestScore = Math.Max(0, bestScore); bestWave = Mathf.Max(0, PlayerPrefs.GetInt("MageArena.Record.Wave", 0));
        if (!run.RestoredFromTransition || !run.CanEnterEndless)
        { Phase = ArenaPhase.EntryRequired; LockCharacter(); return; }
        if (crawlerPrefab == null || sentinelPrefab == null || elitePrefab == null || portalPrefab == null || origins == null || origins.Length != 4)
        { Debug.LogError("Arena requires the existing crawler, sentinel, elite and four portals.", this); Phase = ArenaPhase.EntryRequired; LockCharacter(); return; }
        var actors = new GameObject("Endless wave actors"); SceneManager.MoveGameObjectToScene(actors, gameObject.scene); enemies = actors.transform;
        portals = new ExplorationSpawnPortal[4];
        for (int i = 0; i < 4; i++)
        {
            portals[i] = Instantiate(portalPrefab, origins[i], Quaternion.LookRotation(-origins[i].normalized));
            SceneManager.MoveGameObjectToScene(portals[i].gameObject, gameObject.scene); portals[i].BindArena(this, i);
        }
        Wave = 1; BeginPreparation();
        run.SaveArenaEntryCheckpoint();
    }
    private void BeginPreparation()
    {
        Phase = ArenaPhase.Preparing; nextRequested = false; plan = null; released = 0;
        waveTheme=RiftText.SourceKey(new EndlessWavePlan(Wave).Theme);
        readyAt = Time.time + preparationSeconds;
    }
    float OffensivePower()
    {
        float power=1;
        foreach(var skill in progression.Catalog)
        {
            if(skill.skillId==SkillProgressionDefinition.Shield||skill.skillId=="blink-step"||progression.Rank(skill.skillId)==0)continue;
            var stats=progression.Stats(skill.skillId);
            if(stats!=null)power=Mathf.Max(power,stats.damageMultiplier/Mathf.Sqrt(Mathf.Max(.01f,stats.cooldownMultiplier)));
        }
        return power;
    }
    public bool RequestNextWave()
    {
        if (Phase != ArenaPhase.Preparing || health == null || health.IsDead) return false;
        nextRequested = true; return true;
    }
    private void Update()
    {
        if (Phase == ArenaPhase.EntryRequired || Phase == ArenaPhase.Finished || health == null || health.IsDead || PlayerPauseMenu.BlocksGameplay || Time.timeScale <= 0) return;
        ElapsedSeconds += Time.deltaTime;
        if (pendingExperience > 0) { progression.GrantExperience(pendingExperience); pendingExperience = 0; }
        if (finishRequested) { finishRequested = false; Finish(true); return; }
        if (Phase == ArenaPhase.Preparing)
        {
            if (!nextRequested && Time.time < readyAt) return;
            plan = new EndlessWavePlan(Wave,OffensivePower()); waveTheme=RiftText.SourceKey(plan.Theme);
            released = 0; Phase = ArenaPhase.Fighting; nextSpawnAt = Time.time + .5f;
        }
        if (RemainingSpawns > 0 && living.Count < AliveLimit)
        {
            if (Time.time >= nextSpawnAt) TrySpawn();
            else if (nextSpawnAt-Time.time <= MagePortalVfx.SpawnLeadTime &&
                TryFindSpawnPoint(plan.Kind(released),out int previewOrigin,out _)) portals[previewOrigin]?.PrepareSpawn();
        }
        if (RemainingSpawns == 0 && living.Count == 0)
        {
            CompletedWaves++;
            progression.GrantExperience(plan.CompletionExperience);
            if (Wave < int.MaxValue) Wave++;
            BeginPreparation();
        }
        foreach (var enemy in living.Keys)
            if (enemy == null && !missingReported) { missingReported = true; Debug.LogWarning("Arena actor removed without death; wave completion withheld.", this); }
    }
    private bool TryFindSpawnPoint(int kind, out int origin, out Vector3 position)
    {
        EnemyHealth template = kind == 0 ? crawlerPrefab : kind == 1 ? sentinelPrefab : elitePrefab;
        var templateAgent = template.GetComponent<NavMeshAgent>();
        float spawnRadius=templateAgent!=null?templateAgent.radius:.6f;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            origin = (originCursor + attempt) % 4;
            position = origins[origin];
            var delta = position - transform.position; delta.y = 0;
            float playerClearance=Mathf.Max(2.5f,spawnRadius+.8f);
            if (delta.sqrMagnitude < playerClearance*playerClearance) continue;
            bool occupied = false;
            foreach (var actor in living.Keys)
                if (actor != null) { var separation = actor.transform.position - position; separation.y = 0;float clearance=spawnRadius+(actor.IsBoss?2.5f:.6f)+.25f; if (separation.sqrMagnitude < clearance*clearance) { occupied = true; break; } }
            if (occupied) continue;
            var filter = new NavMeshQueryFilter { agentTypeID = templateAgent != null ? templateAgent.agentTypeID : 0, areaMask = NavMesh.AllAreas };
            if (!NavMesh.SamplePosition(position, out var hit, 1f, filter)) continue;
            position = hit.position + Vector3.up * (kind == 1 ? 2.6f : .04f);
            return true;
        }
        origin = -1; position = default; return false;
    }
    private void TrySpawn()
    {
        if(plan==null||RemainingSpawns<=0||living.Count>=AliveLimit)return;
        int kind = plan.Kind(released);
        if(kind==2&&livingBosses>=EndlessWavePlan.MaximumBosses)return;
        if (!TryFindSpawnPoint(kind,out int origin,out Vector3 position)) { nextSpawnAt = Time.time + .15f; return; }
        EnemyHealth template = kind == 0 ? crawlerPrefab : kind == 1 ? sentinelPrefab : elitePrefab;
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        var enemy = Instantiate(template, position, Quaternion.identity, enemies);
        enemy.ConfigureArenaHealth(plan.HealthMultiplier);
        var brain = enemy.GetComponent<CombatEnemyBrain>(); brain.SetPlayer(health); brain.enabled = true;
        living.Add(enemy, kind); enemy.Died += EnemyDied;
        if(kind==2)livingBosses++;
        enemy.gameObject.SetActive(true); brain.AlertToAttack(transform);
        portals[origin]?.NotifySpawn(enemy);
        double milliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        MaximumSpawnMilliseconds = Math.Max(MaximumSpawnMilliseconds, milliseconds); SpawnSamples++;
        released++; originCursor = (origin + 1) % 4; nextSpawnAt = Time.time + spawnInterval;
    }
    private void EnemyDied(EnemyHealth enemy)
    {
        if (Phase != ArenaPhase.Fighting || !living.TryGetValue(enemy, out int kind)) return;
        living.Remove(enemy); enemy.Died -= EnemyDied;
        if(kind==2)livingBosses--;
        if (health.IsDead) return;
        Kills++;
        int experience = plan.ExperienceFor(kind);
        if (!PlayerPauseMenu.BlocksGameplay) progression.GrantExperience(experience);
        else pendingExperience += experience;
    }
    public bool Finish(bool voluntary)
    {
        if (Phase == ArenaPhase.EntryRequired || Phase == ArenaPhase.Finished || run == null) return false;
        if (pendingExperience > 0 && !health.IsDead)
        {
            // A paused voluntary exit must settle genuine death awards before freezing results.
            if (PlayerPauseMenu.BlocksGameplay)
            { finishRequested = true; GetComponent<PlayerPauseMenu>()?.SetPaused(false); return true; }
            progression.GrantExperience(pendingExperience); pendingExperience = 0;
        }
        run.SaveArenaProgressCheckpoint(pendingExperience); pendingExperience = 0;
        VoluntaryExit = voluntary; Phase = ArenaPhase.Finished;
        bestScore = Math.Max(bestScore, Score); bestWave = Math.Max(bestWave, CompletedWaves);
        PlayerPrefs.SetString("MageArena.Record.Score", bestScore.ToString(CultureInfo.InvariantCulture));
        PlayerPrefs.SetInt("MageArena.Record.Wave", bestWave); PlayerPrefs.Save();
        LockCharacter(); return true;
    }
    private void LockCharacter()
    {
        GetComponent<PlayerPauseMenu>().SetCompletionBlocked(true);
        GetComponent<PlayerMageSkills>()?.Cancel();
        foreach (var type in new[]{typeof(ThirdPersonPlayerController),typeof(PlayerSpellCaster),typeof(PlayerMageSkills),typeof(PlayerMagicShield),typeof(PlayerInteractor),typeof(PlayerCombatHealth),typeof(UltimateAbilityController)})
            if (GetComponent(type) is Behaviour component) component.enabled = false;
        var camera = Camera.main;
        if (camera != null) { var orbit = camera.GetComponent<ThirdPersonOrbitCamera>(); if (orbit != null) orbit.enabled = false; var zoom = camera.GetComponent<ScrollWheelCameraZoom>(); if (zoom != null) zoom.enabled = false; }
        Time.timeScale = 0; AudioListener.pause = true; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }
    private void OnDestroy() { foreach (var enemy in living.Keys) if (enemy != null) enemy.Died -= EnemyDied; }
    private void OnGUI()
    {
        if (Phase != ArenaPhase.Finished && Phase != ArenaPhase.EntryRequired) return;
        GUI.depth = -200;
        var previousSkin=GUI.skin; GUI.skin=MageUITheme.Skin;
        Matrix4x4 original = GUI.matrix;
        float scale = Mathf.Max(.1f, Mathf.Min(Screen.width / 960f, Screen.height / 720f));
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960 * scale) / 2, (Screen.height - 720 * scale) / 2), Quaternion.identity, Vector3.one * scale);
        Color color = GUI.color; GUI.color = new Color(.02f,.035f,.055f,.97f); GUI.DrawTexture(new Rect(-960,-720,2880,2160), Texture2D.whiteTexture); GUI.color = color;
        GUILayout.BeginArea(new Rect(180,100,600,520), GUI.skin.window);
        GUILayout.Label(Phase == ArenaPhase.EntryRequired ? RiftText.Get("gameplay.arena_portal_required") : VoluntaryExit ? RiftText.Get("gameplay.run_ended") : RiftText.Get("gameplay.defeat_endless_arena"), new GUIStyle(GUI.skin.label){fontSize=28,alignment=TextAnchor.MiddleCenter});
        GUILayout.Space(24);
        if (Phase == ArenaPhase.EntryRequired) GUILayout.Label(RiftText.Get("gameplay.defeat_the_guardian_collect_the_epic_staff_and_enter_the_portal_in"));
        else
        {
            GUILayout.Label(RiftText.Get("gameplay.school") + MageUITheme.School(GetComponent<MageLoadoutController>().Specialization.school) + RiftText.Get("gameplay.final_level") + progression.Level);
            GUILayout.Label(RiftText.Get("gameplay.wave_reached") + Wave + RiftText.Get("gameplay.waves_completed") + CompletedWaves);
            GUILayout.Label(RiftText.Get("gameplay.time_in_arena") + TimeSpan.FromSeconds(ElapsedSeconds).ToString(@"mm\:ss") + RiftText.Get("gameplay.run_time") + TimeSpan.FromSeconds(run.ElapsedSeconds).ToString(@"mm\:ss"));
            GUILayout.Label(RiftText.Get("gameplay.arena_kills") + Kills + RiftText.Get("gameplay.run_kills") + (run.DefeatedEnemies + Kills));
            GUILayout.Label(RiftText.Get("gameplay.score") + Score + RiftText.Get("gameplay.local_best") + bestScore + RiftText.Get("gameplay.best_completed_wave") + bestWave);
            GUILayout.Space(30);
            if (run.CanRetryArena && GUILayout.Button(RiftText.Get("gameplay.return_to_arena"), GUILayout.Height(44))) run.RetryArena();
            if (GUILayout.Button(RiftText.Get("gameplay.play_again"), GUILayout.Height(44))) run.RestartRun();
        }
        if (GUILayout.Button(RiftText.Get("gameplay.main_menu"), GUILayout.Height(44))) run.ReturnToMenu();
        GUILayout.EndArea(); GUI.matrix = original; GUI.skin=previousSkin;
    }
}

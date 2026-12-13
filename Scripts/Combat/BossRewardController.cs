using System;
using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent]
public sealed class BossRewardController : MonoBehaviour
{
    [SerializeField] private EnemyHealth boss;
    [SerializeField] private EnemyHealth[] bosses = Array.Empty<EnemyHealth>();
    [SerializeField] private MageLoadoutController player;
    [SerializeField] private Transform rewardPoint;
    public bool BossDefeated { get; private set; }
    public EpicStaffPickup Drop { get; private set; }
    public EnemyHealth FinalGuardian => boss;
    public MageLoadoutController Player => player;
    private EnemyHealth[] trackedBosses;
    private void Awake()
    {
        trackedBosses = player != null && player.GetComponent<PlayerRunSession>() != null ? new[] { boss } :
            bosses.Length > 0 ? bosses : new[] { boss };
        if (player == null || Array.Exists(trackedBosses, enemy => enemy == null || !enemy.IsBoss) ||
            bosses.Length == 0 && rewardPoint == null)
        { Debug.LogError("Boss reward references are incomplete.", this); enabled = false; return; }
        foreach (var enemy in trackedBosses) enemy.Died += OnBossDied;
    }
    private void OnDestroy()
    {
        if (trackedBosses == null) return;
        foreach (var enemy in trackedBosses) if (enemy != null) enemy.Died -= OnBossDied;
    }
    private void OnBossDied(EnemyHealth dead)
    {
        if (BossDefeated || Array.IndexOf(trackedBosses, dead) < 0) return;
        var run = player.GetComponent<PlayerRunSession>();
        if (run != null && (!run.RecordFinalGuardianDefeat(this, dead) || run.EpicRewardCollected)) return;
        var staff = player.Specialization == null ? null : player.Specialization.staff;
        if (staff == null) { Debug.LogError("Selected specialization has no staff reward data.", this); return; }
        BossDefeated = true; // Reserve the single drop immediately, even before pickup.
        CreateDrop(staff, bosses.Length > 0 ? dead.transform.position : rewardPoint.position);
    }
    internal void RestoreCheckpoint(PlayerRunSession run)
    {
        if (player == null || player.GetComponent<PlayerRunSession>() != run || !run.FinalGuardianDefeated) return;
        BossDefeated = true;
        if (!run.EpicRewardCollected && Drop == null && player.Specialization?.staff != null)
            CreateDrop(player.Specialization.staff, bosses.Length > 0 ? boss.transform.position : rewardPoint.position);
    }
    void CreateDrop(EpicStaffData staff, Vector3 position)
    {
        var root = new GameObject(staff.displayName + " - boss reward");
        root.transform.SetParent(transform, false);
        root.transform.position = position;
        var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
        if (NavMesh.SamplePosition(root.transform.position, out var floor, 3, filter)) root.transform.position = floor.position;
        var shape = root.AddComponent<SphereCollider>(); shape.isTrigger = true; shape.radius = 0.8f; shape.center = Vector3.up;
        Drop = root.AddComponent<EpicStaffPickup>();
        Drop.Initialize(staff, player);
    }
}

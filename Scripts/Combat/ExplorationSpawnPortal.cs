using UnityEngine;

// Spawn/transition ownership stays here; presentation mirrors the same authoritative state.
public sealed class ExplorationSpawnPortal : MonoBehaviour, IInteractable
{
    [SerializeField] private TextMesh stateLabel;
    [SerializeField] private GameObject openPanel;
    private MagePlaygroundEncounterBindings encounter;
    private PlayerRunSession exitRun;
    private EndlessArenaController arena;
    private int memberIndex;
    private MagePortalVfx vfx;
    private bool checkedVfx;
    private bool soundStateKnown, previousOpen;
    public float VisualOpenness => vfx!=null?vfx.Openness:IsOpen?1:0;
    public void PrepareSpawn() { EnsureVfx(); vfx?.PrepareSpawn(); }
    public void NotifySpawn(EnemyHealth enemy = null)
    {
        EnsureVfx(); vfx?.Pulse();
        if(vfx!=null && enemy!=null) PortalEnemyArrival.Play(enemy,transform);
        MageAudio.Play(MageSound.PortalSpawn,transform.position);
        if(vfx!=null) MageCombatVfx.Spawn(transform.position+Vector3.up*.2f,new Color(1,.45f,.15f),.7f,.45f,6);
    }
    private void EnsureVfx()
    {
        if(checkedVfx) return; checkedVfx=true;
        if(!MageVfxResources.IsGameplay(gameObject.scene)) return;
        vfx=gameObject.AddComponent<MagePortalVfx>(); vfx.Initialize();
        // The rift VFX replaces the prototype frame only in the production scenes.
        foreach (string frame in new[] { "Left frame", "Right frame", "Top frame" })
        {
            var node = transform.Find(frame);
            if (node != null && node.TryGetComponent<Renderer>(out var renderer)) renderer.enabled = false;
        }
    }
    public bool IsOpen => exitRun != null ? exitRun.CanEnterEndless : arena != null ?
        arena.Phase == EndlessArenaController.ArenaPhase.Fighting && arena.RemainingSpawns > 0 : encounter != null && !encounter.IsCleared;
    public bool CanInteract => exitRun != null && exitRun.CanEnterEndless && !PlayerPauseMenu.BlocksGameplay &&
        (exitRun.transform.position - transform.position).sqrMagnitude < 16 && exitRun.GetComponent<PlayerAbilityLoadout>().CanEdit(out _);
    public string InteractionLabel => RiftText.Get("gameplay.enter_the_endless_arena");
    public void Interact() { if (CanInteract) exitRun.TryEnterArena(this); }
    public void Bind(MagePlaygroundEncounterBindings owner, int index) { encounter = owner; memberIndex = index; }
    public void BindExit(PlayerRunSession run)
    {
        exitRun = run; encounter = null;
        var trigger = gameObject.AddComponent<BoxCollider>(); trigger.isTrigger = true;
        trigger.center = new Vector3(0,1.5f,0); trigger.size = new Vector3(2.8f,3f,.8f);
    }
    public void BindArena(EndlessArenaController owner, int index) { arena = owner; memberIndex = index; encounter = null; exitRun = null; }
    private void LateUpdate()
    {
        EnsureVfx(); vfx?.SetState(IsOpen,exitRun!=null);
        bool audibleOpen=exitRun!=null || vfx==null?IsOpen:vfx.IsSpawnActive;
        if(soundStateKnown && previousOpen!=audibleOpen) MageAudio.Play(audibleOpen?MageSound.PortalOpen:MageSound.PortalSeal,transform.position);
        previousOpen=audibleOpen; soundStateKnown=true;
        if (openPanel != null) openPanel.SetActive(IsOpen && vfx==null);
        if (stateLabel == null) return;
        if (stateLabel.TryGetComponent<Renderer>(out var labelRenderer))
            labelRenderer.enabled = vfx == null || (exitRun != null && CanInteract) ||
                (encounter != null && encounter.BlockedSpawnIndex == memberIndex);
        stateLabel.text = exitRun != null ? IsOpen ? RiftText.Get("gameplay.passage_open_f") : RiftText.Get("gameplay.guardian_s_seal") :
            arena != null ? IsOpen ? RiftText.Get("gameplay.rift") + (memberIndex + 1) + RiftText.Get("gameplay.invasion") : RiftText.Get("gameplay.rift") + (memberIndex + 1) + RiftText.Get("gameplay.sealed") :
            encounter == null ? RiftText.Get("gameplay.rift_2") : encounter.IsCleared ? RiftText.Get("gameplay.sealed_rift") :
            encounter.BlockedSpawnIndex == memberIndex ? RiftText.Get("gameplay.move_away_from_the_rift") :
            encounter.HasSpawned(memberIndex) ? RiftText.Get("gameplay.rift_in_combat") : RiftText.Get("gameplay.rift_invasion");
        if (Camera.main != null) stateLabel.transform.rotation = Quaternion.LookRotation(Camera.main.transform.forward);
    }
}

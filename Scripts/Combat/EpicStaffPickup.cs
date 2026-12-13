using UnityEngine;

[DisallowMultipleComponent]
public sealed class EpicStaffPickup : MonoBehaviour, IInteractable
{
    public EpicStaffData Staff { get; private set; }
    private MageLoadoutController player;
    private Transform rewardLabel;
    void OnEnable(){RiftText.Changed+=RefreshRewardLabel;}
    void OnDisable(){RiftText.Changed-=RefreshRewardLabel;}
    void RefreshRewardLabel()
    {
        if(rewardLabel!=null&&Staff!=null)rewardLabel.GetComponent<TextMesh>().text=Staff.LocalizedName()+(Staff.visual==null?RiftText.Get("content.model_unavailable_2"):RiftText.Get("content.unlock_ultimate_2"));
    }
    public bool Collected { get; private set; }
    public bool CanInteract => isActiveAndEnabled && !Collected && player != null && !player.HasEpicStaff && Staff != null && Staff.visual != null && player.Specialization.staff == Staff &&
        (player.GetComponent<PlayerRunSession>() == null || player.GetComponent<PlayerRunSession>().CanCollectEpicReward(this));
    public string InteractionLabel => Staff == null ? RiftText.Get("content.epic_staff") : Staff.visual == null ? Staff.LocalizedName() + RiftText.Get("content.model_unavailable") : RiftText.Get("content.empower") + Staff.LocalizedName() + RiftText.Get("content.unlock_ultimate");
    public void Initialize(EpicStaffData staff, MageLoadoutController recipient)
    {
        Staff = staff;
        player = recipient;
        if (staff.visual != null)
        {
            var model = Instantiate(staff.visual, transform, false);
            model.transform.localPosition = Vector3.up;
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (var body in model.GetComponentsInChildren<Rigidbody>()) { body.isKinematic = true; body.detectCollisions = false; }
        }
        // Missing source models remain explicit, without fabricating a replacement staff.
        var label = new GameObject("Reward label").AddComponent<TextMesh>();
        label.transform.SetParent(transform, false);
        label.transform.localPosition = Vector3.up * 2;
        label.text = staff.LocalizedName() + (staff.visual == null ? RiftText.Get("content.model_unavailable_2") : RiftText.Get("content.unlock_ultimate_2"));
        label.characterSize = 0.12f; label.fontSize = 32; label.anchor = TextAnchor.MiddleCenter;
        rewardLabel = label.transform;
        // The interaction HUD identifies the reward; retain missing-model diagnostics.
        label.GetComponent<Renderer>().enabled = !MageVfxResources.IsGameplay(gameObject.scene) || staff.visual == null;
    }
    public void Interact()
    {
        if (!CanInteract || !player.EquipStaffReward(Staff, this)) return;
        Collected = true;
        MageAudio.Play(MageSound.SkillLearn,transform.position,MageAudioLane.Feedback);
        player.GetComponent<PlayerRunSession>()?.RecordEpicRewardCollection(this);
        gameObject.SetActive(false);
    }
    private void LateUpdate() { if (rewardLabel != null && Camera.main != null) rewardLabel.rotation = Quaternion.LookRotation(Camera.main.transform.forward); }
}

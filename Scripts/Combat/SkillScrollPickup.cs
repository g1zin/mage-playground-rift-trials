using UnityEngine;

[DisallowMultipleComponent]
public sealed class SkillScrollPickup : MonoBehaviour, IInteractable
{
    [SerializeField] private SkillProgressionDefinition skill;
    [SerializeField] private Transform visual;
    [SerializeField, Min(1)] private int duplicateExperience = 25;
    private PlayerSkillProgression player;
    private bool collected;
    public SkillProgressionDefinition Skill => skill;
    // Retain authored references and source assets, but retire world scroll pickups.
    // Encounter rewards can reactivate these objects, so suppress every activation.
    private void OnEnable() => gameObject.SetActive(false);
    public void Initialize(SkillProgressionDefinition definition, Transform model) { skill = definition; visual = model; }
    private bool EquipmentOnly => player != null && player.GetComponent<PlayerRunSession>() != null &&
        (skill?.skillId == SkillProgressionDefinition.Shield || skill?.skillId == "blink-step");
    public bool CanInteract => isActiveAndEnabled && !collected && !EquipmentOnly && player != null &&
        (player.CanCollect(skill) || player.CanCollectDuplicateScroll(skill));
    public string InteractionLabel => skill == null ? RiftText.Get("gameplay.scroll") : player != null && player.UsesTalentPoints ?
        skill.LocalizedName() + (player.Rank(skill.skillId) > 0 ? RiftText.Get("gameplay.already_learned") + duplicateExperience + RiftText.Get("gameplay.xp_2") : RiftText.Get("gameplay.learn_rank_1")) :
        player != null && !player.CanCollect(skill) ? skill.LocalizedName() + RiftText.Get("gameplay.max_rank") :
        (player != null && player.Rank(skill.skillId) > 0 ? RiftText.Get("gameplay.upgrade") : RiftText.Get("gameplay.learn")) + skill.LocalizedName() + RiftText.Get("gameplay.rank_4") + (player == null ? 1 : player.Rank(skill.skillId) + 1);

    private void Start()
    {
        foreach (var candidate in FindObjectsByType<PlayerSkillProgression>(FindObjectsSortMode.None))
            if (candidate.gameObject.scene == gameObject.scene) { player = candidate; break; }
        SuppressUnusableScroll();
    }
    private void SuppressUnusableScroll()
    {
        if (EquipmentOnly || player != null && player.UsesTalentPoints && skill != null &&
            player.Rank(skill.skillId) > 0 && player.Level == player.MaximumLevel) gameObject.SetActive(false);
    }
    public void Interact()
    {
        if (!CanInteract) return;
        bool success = player.UsesTalentPoints && player.Rank(skill.skillId) > 0 ?
            player.CollectDuplicateScroll(skill, duplicateExperience) : player.Collect(skill);
        if (!success) return;
        collected = true;
        gameObject.SetActive(false);
    }
    private void Update()
    {
        SuppressUnusableScroll();
        if (visual != null && Time.deltaTime > 0)
        {
            visual.localPosition = Vector3.up * (0.8f + Mathf.Sin(Time.time * 1.8f + transform.position.x) * 0.08f);
            visual.Rotate(Vector3.up, 22 * Time.deltaTime, Space.World);
        }
    }
}

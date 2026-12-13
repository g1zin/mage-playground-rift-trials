using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using MagePlayground.Cosmetics;

[DefaultExecutionOrder(-350)]
[DisallowMultipleComponent]
public sealed class MageLoadoutController : MonoBehaviour
{
    [SerializeField] private MageSpecializationData[] specializations;
    private MageSpecializationData specialization;
    public MageSpecializationData Specialization => specialization != null ? specialization : Array.Find(specializations ?? Array.Empty<MageSpecializationData>(), d => d != null && d.school == MageSelectionState.Selected);
    public bool HasEpicStaff { get; private set; }
    public GameObject EquippedStaff { get; private set; }
    public bool HasEquippedEpicStaff => HasEpicStaff && EquippedStaff != null && EquippedStaff.activeInHierarchy;
    public Transform StaffMuzzle { get; private set; }
    public bool VisualsApplied { get; private set; }
    private EpicStaffData equippedStaffDefinition;
    public event Action EquipmentChanged;
    private void Awake() => specialization = Specialization;
    private void Start()
    {
        if (specialization == null) { Debug.LogError("Missing mage specialization data.", this); return; }
        // The original staff remains equipped until the ultimate reward is collected.
        if (!HasEpicStaff && !AttachSchoolStaff(specialization.startingStaff)) Debug.LogError("Could not attach the starting school staff.", this);
        // Do not substitute the base mesh when the referenced robe is unavailable.
        var cosmetics = GetComponent<PlayerCosmeticEquipment>();
        // Start bareheaded; collectible hats use the same original character model.
        bool hat = specialization.hat != null && cosmetics != null && cosmetics.HideOriginalHat();
        bool shoulders = GetComponent<PlayerRunSession>() != null ||
            specialization.shoulders != null && cosmetics != null && cosmetics.Equip(specialization.shoulders);
        bool robe = TryEquipRobe(specialization.robe);
        VisualsApplied = hat && shoulders && robe;
    }
    private bool TryEquipRobe(GameObject prefab)
    {
        if (prefab == null) return false;
        var animator = GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman) return false;
        var boneMap = new Dictionary<string, Transform>();
        foreach (var bone in animator.GetComponentsInChildren<Transform>()) boneMap[bone.name] = bone;
        var instance = Instantiate(prefab, animator.transform, false);
        instance.SetActive(false);
        var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var cape = instance.GetComponent<MageCapeSimulation>();
        var capeRoots = new List<Transform>();
        bool Reject()
        {
            foreach (var root in capeRoots) if (root != null) Destroy(root.gameObject);
            Destroy(instance);
            return false;
        }
        if (skins.Length == 0) return Reject();
        if (cape != null)
        {
            var capeBones = new List<Transform>();
            foreach (var bone in instance.GetComponentsInChildren<Transform>(true))
                if (bone.name.StartsWith("DEF-CAPE_", StringComparison.Ordinal)) capeBones.Add(bone);
            if (capeBones.Count != 15) return Reject();
            foreach (var bone in capeBones)
            {
                if (bone.parent == null) return Reject();
                if (!bone.parent.name.StartsWith("DEF-CAPE_", StringComparison.Ordinal))
                {
                    if (!boneMap.TryGetValue(bone.parent.name, out var parent)) return Reject();
                    bone.SetParent(parent, false);
                    capeRoots.Add(bone);
                }
                boneMap[bone.name] = bone;
            }
            cape.OwnRoots(capeRoots.ToArray());
        }
        foreach (var skin in skins)
        {
            var bones = skin.bones;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] == null || !boneMap.TryGetValue(bones[i].name, out bones[i])) return Reject();
            skin.bones = bones;
            if (skin.rootBone != null && boneMap.TryGetValue(skin.rootBone.name, out var root)) skin.rootBone = root;
        }
        foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (!skin.transform.IsChildOf(instance.transform)) skin.enabled = false;
        foreach (var extraAnimator in instance.GetComponentsInChildren<Animator>(true)) extraAnimator.enabled = false;
        if (cape != null) cape.Bind(animator);
        instance.SetActive(true);
        var hood=new List<Renderer>();
        foreach(var skin in skins)
            if(skin.name.StartsWith("HC_01_",StringComparison.Ordinal)||skin.name.StartsWith("HC_02_",StringComparison.Ordinal)||skin.name.StartsWith("HC_03_",StringComparison.Ordinal))hood.Add(skin);
        GetComponent<PlayerCosmeticEquipment>()?.BindHood(hood.ToArray());
        return true;
    }

    public bool EquipStaff(EpicStaffData staff) => EquipStaff(staff, null, false);
    internal bool EquipStaffReward(EpicStaffData staff, EpicStaffPickup source) => EquipStaff(staff, source, false);
    internal bool RestoreEpicStaff(EpicStaffData staff) => EquipStaff(staff, null, true);
    private bool EquipStaff(EpicStaffData staff, EpicStaffPickup source, bool restoring)
    {
        var run = GetComponent<PlayerRunSession>();
        if (run != null && (restoring ? !run.FinalGuardianDefeated || !run.EpicRewardCollected : !run.CanCollectEpicReward(source))) return false;
        var health = GetComponent<PlayerCombatHealth>();
        if (!isActiveAndEnabled || health == null || health.IsDead || PlayerPauseMenu.BlocksGameplay || HasEpicStaff || specialization == null || staff == null || staff != specialization.staff || staff.school != specialization.school || staff.visual == null || staff.ultimate == null || staff.ultimate.school != staff.school) return false;
        var ultimate = GetComponent<UltimateAbilityController>();
        if (ultimate == null || !AttachSchoolStaff(staff)) return false;
        HasEpicStaff = true;
        if (!ultimate.Unlock(staff)) { HasEpicStaff = false; return false; }
        EquipmentChanged?.Invoke();
        return true;
    }
    private bool AttachSchoolStaff(EpicStaffData staff)
    {
        if (EquippedStaff != null && equippedStaffDefinition == staff) return true;
        if (staff == null || staff.visual == null) return false;
        var animator = GetComponentInChildren<Animator>();
        var hand = animator != null && animator.isHuman ? animator.GetBoneTransform(staff.hand) : null;
        if (hand == null) return false;
        var instance = Instantiate(staff.visual, hand, false);
        instance.transform.localPosition = staff.localPosition;
        instance.transform.localRotation = Quaternion.Euler(staff.localEulerAngles);
        instance.transform.localScale = staff.localScale;
        foreach (var collider in instance.GetComponentsInChildren<Collider>()) collider.enabled = false;
        foreach (var body in instance.GetComponentsInChildren<Rigidbody>()) { body.isKinematic = true; body.detectCollisions = false; }
        var previousStaff = EquippedStaff;
        EquippedStaff = instance;
        equippedStaffDefinition = staff;
        StaffMuzzle = instance.transform.Find("Staff Muzzle");
        if (previousStaff != null) { previousStaff.SetActive(false); Destroy(previousStaff); }
        foreach (var previous in GetComponentsInChildren<PlayerStaffVisual>())
            if (!previous.transform.IsChildOf(instance.transform)) previous.gameObject.SetActive(false);
        return true;
    }
}

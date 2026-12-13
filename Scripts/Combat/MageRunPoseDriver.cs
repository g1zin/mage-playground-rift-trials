using System.Collections.Generic;
using UnityEngine;

// Animator evaluates between Update and LateUpdate. Restore our previous delta
// first; apply only after the production animation/attack driver has finished.
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public sealed class MageRunPoseDriver : MonoBehaviour
{
    private MageRunPoseProfile profile;
    private Animator animator;
    private MageLoadoutController loadout;
    private PlayerCombatHealth health;
    private readonly List<AnimatorClipInfo> clips = new List<AnimatorClipInfo>();
    private readonly List<Transform> modified = new List<Transform>();
    private readonly List<Quaternion> baseRotations = new List<Quaternion>();
    private Transform staff;
    private Vector3 staffPosition;
    private Quaternion staffRotation;
    private bool applied;

    private void Start()
    {
        profile = Resources.Load<MageRunPoseProfile>("MageRunPose");
        animator = GetComponentInChildren<Animator>();
        loadout = GetComponent<MageLoadoutController>();
        health = GetComponent<PlayerCombatHealth>();
    }
    private void Update() { if (!PlayerPauseMenu.BlocksGameplay) Restore(); }
    private void OnDisable() => Restore();
    private void Restore()
    {
        if (!applied) return;
        for (int i = 0; i < modified.Count; i++)
            if (modified[i] != null) modified[i].localRotation = baseRotations[i];
        if (staff != null) { staff.localPosition = staffPosition; staff.localRotation = staffRotation; }
        modified.Clear(); baseRotations.Clear(); staff = null; applied = false;
    }
    public static float Weight(Animator animator, AnimationClip runClip, List<AnimatorClipInfo> buffer)
    {
        if (runClip == null || animator == null || !animator.isActiveAndEnabled) return 0;
        // Upper-body actions, damage and abilities keep their authored priority.
        for (int i = 1; i < animator.layerCount; i++)
            if (animator.GetLayerWeight(i) > .001f) return 0;
        float transition = animator.IsInTransition(0) ? Mathf.Clamp01(animator.GetAnimatorTransitionInfo(0).normalizedTime) : 0;
        animator.GetCurrentAnimatorClipInfo(0, buffer);
        float weight = 0;
        foreach (var item in buffer) if (item.clip == runClip) weight += item.weight * (1 - transition);
        if (animator.IsInTransition(0))
        {
            animator.GetNextAnimatorClipInfo(0, buffer);
            foreach (var item in buffer) if (item.clip == runClip) weight += item.weight * transition;
        }
        return Mathf.Clamp01(weight);
    }
    private void LateUpdate()
    {
        if (PlayerPauseMenu.BlocksGameplay || Time.deltaTime <= 0 || profile == null || animator == null ||
            health != null && health.IsDead) return;
        float weight = Weight(animator, profile.runClip, clips);
        if (weight < .0001f) return;
        foreach (var offset in profile.pose.bones)
        {
            var bone = animator.GetBoneTransform(offset.bone);
            if (bone == null) continue;
            modified.Add(bone); baseRotations.Add(bone.localRotation);
        }
        profile.pose.ApplyBones(animator, weight);
        if (loadout != null && loadout.EquippedStaff != null)
        {
            staff = loadout.EquippedStaff.transform;
            staffPosition = staff.localPosition; staffRotation = staff.localRotation;
            staff.localPosition += profile.pose.staffPosition * weight;
            staff.localRotation *= Quaternion.Slerp(Quaternion.identity, profile.pose.staffRotation, weight);
        }
        applied = true;
    }
}

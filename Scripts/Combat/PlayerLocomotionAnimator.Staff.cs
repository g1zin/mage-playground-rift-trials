using UnityEngine;

public sealed partial class PlayerLocomotionAnimator
{
    private StaffCombatAnimationSet staffAnimations;
    private int staffLayer = -1, staffPhase = -1;
    private float staffTime;
    private float staffPlayback = 1;
    private static readonly int StaffPlayback = Animator.StringToHash("StaffPlayback");
    private Transform[] authoredStaffBones;
    private Vector3[] authoredBasePositions;
    private Quaternion[] authoredBaseRotations;
    private int authoredBaseFrame = -1;
    private Vector3[] staffReleasePositions;
    private Quaternion[] staffReleaseRotations;
    private bool staffReleaseBlend;
    private Transform animatedStaff;
    private Vector3 staffRestPosition;
    private Quaternion staffRestRotation;
    private bool staffApplied;
    private static readonly string[] StaffStates = { "StaffEnter", "StaffHold", "StaffShot", "StaffExit" };

    private void InitializeStaffStance()
    {
        staffLayer = animator.GetLayerIndex("Staff Combat");
        if (staffLayer < 0) return;
        staffAnimations = Resources.Load<StaffCombatAnimationSet>("RecoilStaffCombatAnimations") ??
            Resources.Load<StaffCombatAnimationSet>("AuthoredStaffCombatAnimations") ??
            Resources.Load<StaffCombatAnimationSet>("StaffCombatAnimations");
        animator.SetLayerWeight(staffLayer, 0);
        if (staffAnimations != null && staffAnimations.authoredFrameHold)
        {
            var map = new System.Collections.Generic.Dictionary<string, Transform>();
            foreach (var bone in animator.GetComponentsInChildren<Transform>(true))
                if (!map.ContainsKey(bone.name)) map.Add(bone.name, bone);
            // Robe prefabs can retain a duplicate source skeleton after their skin
            // is rebound. Resolve mapped bones from the live Avatar explicitly.
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var bone = animator.GetBoneTransform((HumanBodyBones)i);
                if (bone != null) map[bone.name] = bone;
            }
            authoredStaffBones = new Transform[staffAnimations.authoredBones.Length];
            authoredBasePositions = new Vector3[authoredStaffBones.Length];
            authoredBaseRotations = new Quaternion[authoredStaffBones.Length];
            staffReleasePositions = new Vector3[authoredStaffBones.Length];
            staffReleaseRotations = new Quaternion[authoredStaffBones.Length];
            for (int i = 0; i < authoredStaffBones.Length; i++)
                map.TryGetValue(staffAnimations.authoredBones[i].bone, out authoredStaffBones[i]);
        }
    }
    private bool BeginStaffStance()
    {
        if (staffAnimations == null || staffLayer < 0 || caster == null || !caster.IsCasting ||
            animator == null || !animator.isActiveAndEnabled || health != null && health.IsDead) return false;
        if (staffAnimations.unityRecoil && (staffPhase == 2 || staffPhase == 3))
        {
            // A new basic attack during the short shot/recovery can reuse the
            // stance. Gameplay release still decides when to restart the pulse.
            PlayStaffPhase(1);
            return true;
        }
        StopTaunt(); ResetIdle(); CancelCast();
        PlayStaffPhase(0);
        return true;
    }
    private void PlayStaffPhase(int next)
    {
        staffReleaseBlend = staffAnimations.unityRecoil && (next == 2 || next == 1 && staffPhase >= 2);
        if (staffReleaseBlend && authoredStaffBones != null)
            for (int i = 0; i < authoredStaffBones.Length; i++)
            {
                var bone = authoredStaffBones[i]; if (bone == null) continue;
                staffReleasePositions[i] = bone.localPosition; staffReleaseRotations[i] = bone.localRotation;
            }
        staffPhase = next; staffTime = 0;
        if (staffAnimations.authoredFrameHold)
        {
            staffPlayback = next == 0 ? staffAnimations.body[0].length / Mathf.Max(.02f, staffAnimations.preparationSeconds) : 1;
            animator.SetFloat(StaffPlayback, staffPlayback);
            animator.SetLayerWeight(staffLayer, next == 0 ? 0 : 1);
            // Hold and Shot share the exact configured source-frame pose. A direct state
            // change avoids advancing the held source or skipping the release start.
            if (next == 1 || next == 2) animator.Play(StaffStates[next], staffLayer, 0);
            else animator.CrossFadeInFixedTime(StaffStates[next], .035f, staffLayer, 0);
            return;
        }
        animator.SetLayerWeight(staffLayer, next == 0 ? 0 : 1);
        // Actual projectile release is the synchronization point. Start at
        // the authored impulse, then recover, without delaying gameplay.
        float offset = next == 2 ? staffAnimations.body[2].length * .5f : 0;
        staffTime = offset;
        animator.CrossFadeInFixedTime(StaffStates[next], next == 2 ? .025f : .05f, staffLayer, offset);
    }
    private bool ReleaseStaffStance()
    {
        if (staffPhase < 0) return false;
        PlayStaffPhase(2); return true;
    }
    private bool UpdateStaffStance(float dt)
    {
        if (staffPhase < 0) return false;
        if (staffAnimations.authoredFrameHold)
        {
            if (caster == null || !caster.isActiveAndEnabled || health != null && health.IsDead)
            { StopStaffStance(); return true; }
            staffTime += dt * staffPlayback;
            float duration = staffAnimations.body[staffPhase].length;
            if (staffPhase == 0)
            {
                animator.SetLayerWeight(staffLayer, Mathf.SmoothStep(0, 1, staffTime / Mathf.Max(.001f, staffPlayback * .035f)));
                if (!caster.IsCasting) PlayStaffPhase(3);
                else if (staffTime >= duration) PlayStaffPhase(1);
            }
            else if (staffPhase == 1 && !caster.IsCasting) PlayStaffPhase(3);
            else if (staffPhase == 2 && staffTime >= duration) PlayStaffPhase(3);
            else if (staffPhase == 3)
            {
                animator.SetLayerWeight(staffLayer, 1 - Mathf.SmoothStep(0, 1, staffTime / Mathf.Max(.001f, duration)));
                if (staffTime >= duration) StopStaffStance();
            }
            return true;
        }
        staffTime += dt;
        float length = staffAnimations.body[staffPhase].length;
        if (staffPhase == 0) animator.SetLayerWeight(staffLayer, Mathf.SmoothStep(0, 1, staffTime / .06f));
        else if (staffPhase == 3) animator.SetLayerWeight(staffLayer, Mathf.SmoothStep(0, 1, (length - staffTime) / .1f));
        if (staffPhase == 0 && staffTime >= length) PlayStaffPhase(1);
        else if (staffPhase == 1 && !caster.IsCasting) PlayStaffPhase(3);
        else if (staffPhase == 2 && staffTime >= length)
            PlayStaffPhase(caster.IsCasting ? 1 : 3);
        else if (staffPhase == 3 && staffTime >= length) StopStaffStance();
        return true;
    }
    private void StopStaffStance()
    {
        staffPhase = -1;
        staffReleaseBlend = false;
        RestoreStaffAttachment();
        if (staffLayer >= 0 && animator != null && animator.isActiveAndEnabled)
        { animator.Play("Empty", staffLayer, 0); animator.SetLayerWeight(staffLayer, 0); }
    }
    private bool AccelerateAuthoredStaffPreparation()
    {
        if (staffPhase < 0 || staffAnimations == null || !staffAnimations.authoredFrameHold) return false;
        if (staffPhase == 0)
        {
            staffPlayback *= 2.2f;
            animator.SetFloat(StaffPlayback, staffPlayback);
        }
        return true;
    }
    private void ApplyAuthoredStaffPose()
    {
        if (staffPhase < 0 || staffAnimations == null || !staffAnimations.authoredFrameHold || authoredStaffBones == null) return;
        // Damage keeps priority over this upper-body layer. Animator supplies the
        // fresh locomotion/cast blend each frame; cache it to make repeated muzzle
        // synchronization in the same frame idempotent.
        if (damageLayer >= 0 && animator.GetLayerWeight(damageLayer) > .001f) return;
        bool captureBase = authoredBaseFrame != Time.frameCount;
        float weight = animator.GetLayerWeight(staffLayer);
        float hold = (staffAnimations.sourceHoldFrame - staffAnimations.sourceFirstFrame) / staffAnimations.sourceFps;
        float end = (staffAnimations.sourceLastFrame - staffAnimations.sourceFirstFrame) / staffAnimations.sourceFps;
        float time = staffPhase == 0 ? Mathf.Min(staffTime, hold) : staffPhase == 1 ? hold :
            staffPhase == 2 ? Mathf.Min(hold + staffTime, end) : end;
        float sample = time * staffAnimations.sourceSampleRate;
        for (int i = 0; i < authoredStaffBones.Length; i++)
        {
            var bone = authoredStaffBones[i]; if (bone == null) continue;
            var track = staffAnimations.authoredBones[i];
            if (captureBase) { authoredBasePositions[i] = bone.localPosition; authoredBaseRotations[i] = bone.localRotation; }
            int a = Mathf.Clamp(Mathf.FloorToInt(sample), 0, track.rotations.Length - 1);
            int b = Mathf.Min(a + 1, track.rotations.Length - 1);
            float t = sample - Mathf.Floor(sample);
            Vector3 position = Vector3.Lerp(track.positions[a], track.positions[b], t);
            Quaternion rotation = Quaternion.Slerp(track.rotations[a], track.rotations[b], t);
            if (staffReleaseBlend)
            {
                float blend = Mathf.SmoothStep(0, 1, staffTime / Mathf.Max(.001f, staffAnimations.releaseBlendSeconds));
                position = Vector3.Lerp(staffReleasePositions[i], position, blend);
                rotation = Quaternion.Slerp(staffReleaseRotations[i], rotation, blend);
            }
            bone.localPosition = Vector3.Lerp(authoredBasePositions[i], position, weight);
            bone.localRotation = Quaternion.Slerp(authoredBaseRotations[i], rotation, weight);
        }
        authoredBaseFrame = Time.frameCount;
    }
    private void RestoreStaffAttachment()
    {
        if (staffApplied && animatedStaff != null)
        { animatedStaff.localPosition = staffRestPosition; animatedStaff.localRotation = staffRestRotation; }
        staffApplied = false;
    }
    private void ApplyStaffAttachment()
    {
        if (staffPhase < 0 || staffAnimations == null) { RestoreStaffAttachment(); return; }
        var loadout = GetComponent<MageLoadoutController>();
        Transform current = loadout != null && loadout.EquippedStaff != null ? loadout.EquippedStaff.transform : null;
        if (current == null)
        {
            var marker = GetComponentInChildren<PlayerStaffVisual>();
            if (marker != null) current = marker.transform;
        }
        if (current == null) return;
        if (animatedStaff != current || !staffApplied)
        {
            RestoreStaffAttachment(); animatedStaff = current;
            staffRestPosition = current.localPosition; staffRestRotation = current.localRotation;
        }
        var clip = staffAnimations.staff[staffPhase];
        if (clip == null) { RestoreStaffAttachment(); return; }
        current.localPosition = Vector3.zero; current.localRotation = Quaternion.identity;
        clip.SampleAnimation(current.gameObject, staffPhase == 1 ? 0 : Mathf.Min(staffTime, clip.length));
        current.localPosition += staffRestPosition;
        current.localRotation = staffRestRotation * current.localRotation;
        staffApplied = true;
    }
    // Caster runs before this driver's LateUpdate. Apply the current staff
    // offset against this frame's animated hand before measuring its muzzle.
    public void SynchronizeStaffAttachmentForCasting()
    {
        ApplyAuthoredStaffPose();
        ApplyStaffAttachment();
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public static class StaffPoseAuthoring
{
    public const string Folder = StaffCombatStancePrototype.Folder;
    public const string LibraryPath = Folder + "/StaffPoses.asset";
    public static readonly HumanBodyBones[] Bones = {
        HumanBodyBones.Spine, HumanBodyBones.Chest,
        HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder,
        HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
        HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
        HumanBodyBones.LeftHand, HumanBodyBones.RightHand
    };
    public static readonly float[] KeyTimes = { .65f, 0f, .5f, .5f };

    public static GameObject CreateRig()
    {
        var actor = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MixamoPlayerSetup.VisualPath));
        actor.name = "Staff Pose — experimental copy";
        var animator = actor.GetComponentInChildren<Animator>();
        animator.transform.localPosition = Vector3.zero;
        animator.transform.localRotation = Quaternion.identity;
        animator.transform.localScale = Vector3.one;
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var component in actor.GetComponentsInChildren<MonoBehaviour>(true)) component.enabled = false;
        return actor;
    }

    public static void Sample(Animator animator, AnimationClip clip, float time, bool overlay)
    {
        animator.enabled = true;
        var graph = PlayableGraph.Create("Staff pose capture");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        AvatarMask mask = null;
        try
        {
            var action = AnimationClipPlayable.Create(graph, clip); action.SetApplyFootIK(false); action.SetTime(time);
            var output = AnimationPlayableOutput.Create(graph, "Pose", animator);
            if (overlay)
            {
                var idle = AnimationClipPlayable.Create(graph, StaffCombatStancePrototype.Source("Idle 01"));
                var mixer = AnimationLayerMixerPlayable.Create(graph, 2);
                graph.Connect(idle, 0, mixer, 0); graph.Connect(action, 0, mixer, 1);
                mixer.SetInputWeight(0, 1); mixer.SetInputWeight(1, 1);
                mask = new AvatarMask();
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i,
                    i == (int)AvatarMaskBodyPart.Body || i == (int)AvatarMaskBodyPart.LeftArm ||
                    i == (int)AvatarMaskBodyPart.RightArm || i == (int)AvatarMaskBodyPart.LeftFingers || i == (int)AvatarMaskBodyPart.RightFingers);
                mixer.SetLayerMaskFromAvatarMask(1, mask); output.SetSourcePlayable(mixer);
            }
            else output.SetSourcePlayable(action);
            graph.Play(); graph.Evaluate(0);
        }
        finally
        {
            graph.Destroy(); if (mask != null) UnityEngine.Object.DestroyImmediate(mask);
            // No Animator or playable graph can overwrite FK while editing.
            animator.enabled = false;
        }
    }

    public static StaffBoneRotation[] Capture(Animator a) => Bones.Where(b => a.GetBoneTransform(b) != null)
        .Select(b => new StaffBoneRotation { bone = b, localRotation = a.GetBoneTransform(b).localRotation }).ToArray();
    public static StaffBoneRotation[] Copy(StaffBoneRotation[] values) => values.Select(v =>
        new StaffBoneRotation { bone = v.bone, localRotation = v.localRotation }).ToArray();
    public static void Apply(Animator a, StaffBoneRotation[] values)
    {
        foreach (var value in values)
        {
            var bone = a.GetBoneTransform(value.bone);
            if (bone != null) bone.localRotation = value.localRotation;
        }
    }
    public static float[] Muscles(Animator a)
    {
        using var handler = new HumanPoseHandler(a.avatar, a.transform);
        var pose = new HumanPose(); handler.GetHumanPose(ref pose);
        return (float[])pose.muscles.Clone();
    }

    public static StaffPoseLibrary LoadOrCreate()
    {
        var existing = AssetDatabase.LoadAssetAtPath<StaffPoseLibrary>(LibraryPath);
        if (existing != null) return existing;
        EnsureFolder(Folder + "/OriginalClips");
        var library = ScriptableObject.CreateInstance<StaffPoseLibrary>();
        library.avatarGuid = AssetDatabase.AssetPathToGUID("Assets/Characters/Mixamo/Player.fbx");
        library.poses = new StaffEditablePose[4];
        var actor = CreateRig(); var animator = actor.GetComponentInChildren<Animator>();
        try
        {
            Sample(animator, StaffCombatStancePrototype.Source("Idle 01"), 0, false);
            library.idleMuscles = Muscles(animator);
            for (int i = 0; i < 4; i++)
            {
                string sourcePath = Folder + "/Staff" + StaffCombatStancePrototype.Phases[i] + ".anim";
                var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(sourcePath);
                if (source == null) throw new InvalidOperationException("Generate the original experimental clips first.");
                string backupPath = Folder + "/OriginalClips/" + source.name + ".anim";
                var backup = AssetDatabase.LoadAssetAtPath<AnimationClip>(backupPath);
                if (backup == null)
                {
                    backup = UnityEngine.Object.Instantiate(source);
                    AssetDatabase.CreateAsset(backup, backupPath);
                }
                Sample(animator, backup, backup.length * KeyTimes[i], true);
                var rotations = Capture(animator); var muscles = Muscles(animator);
                library.poses[i] = new StaffEditablePose {
                    phase = StaffCombatStancePrototype.Phases[i], original = Copy(rotations),
                    originalMuscles = (float[])muscles.Clone(), approved = Copy(rotations),
                    muscles = (float[])muscles.Clone(), draft = Copy(rotations)
                };
            }
            AssetDatabase.CreateAsset(library, LibraryPath);
            AssetDatabase.SaveAssetIfDirty(library);
            return library;
        }
        finally { UnityEngine.Object.DestroyImmediate(actor); }
    }

    public static void LoadPose(Animator a, StaffPoseLibrary library, int phase)
    {
        CheckAvatar(a, library);
        var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/OriginalClips/Staff" + library.poses[phase].phase + ".anim");
        Sample(a, source, source.length * KeyTimes[phase], true);
        var pose = library.poses[phase]; Apply(a, pose.hasDraft ? pose.draft : pose.approved);
    }
    public static void CheckAvatar(Animator a, StaffPoseLibrary library)
    {
        if (!a.isHuman || AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(a.avatar)) != library.avatarGuid)
            throw new InvalidOperationException("Pose library Avatar does not match the preview rig.");
    }
    public static void Draft(Animator a, StaffPoseLibrary library, int phase)
    {
        library.poses[phase].draft = Capture(a); library.poses[phase].hasDraft = true;
        EditorUtility.SetDirty(library);
    }
    public static void Approve(Animator a, StaffPoseLibrary library, int phase)
    {
        CheckAvatar(a, library); Undo.RecordObject(library, "Save staff pose");
        var pose = library.poses[phase]; pose.approved = Capture(a); pose.muscles = Muscles(a);
        if (pose.hasDraft)
        {
            pose.staffApproved = ValidRotation(pose.staffDraft);
            pose.staffPositionApproved = pose.staffPositionDraft;
        }
        pose.draft = Copy(pose.approved); pose.hasDraft = false;
        EditorUtility.SetDirty(library); AssetDatabase.SaveAssetIfDirty(library);
    }

    public static bool AllowedBinding(string name) => Included(name, true) ||
        new[] { "LeftHand.Thumb.", "LeftHand.Little.", "RightHand.Thumb.", "RightHand.Little." }.Any(name.StartsWith);
    private static bool Included(string name, bool chest) =>
        name.StartsWith("Spine ") || chest && name.StartsWith("Chest ") ||
        new[] { "Left", "Right" }.Any(side => new[] { " Shoulder ", " Arm ", " Forearm ", " Hand ", " Thumb ", " Little " }.Any(part => name.StartsWith(side + part)));
    private static string Binding(string name)
    {
        foreach (string side in new[] { "Left", "Right" }) foreach (string finger in new[] { "Thumb", "Little" })
        {
            string prefix = side + " " + finger + " ";
            if (name.StartsWith(prefix)) return side + "Hand." + finger + "." + name.Substring(prefix.Length);
        }
        return name;
    }
    public static void Bake(StaffPoseLibrary library)
    {
        BakeTo(library, Folder);
    }
    public static void BakeTo(StaffPoseLibrary library, string destination)
    {
        string root = Path.GetFullPath(Folder).TrimEnd(Path.DirectorySeparatorChar);
        string resolved = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar);
        if (!resolved.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            !resolved.Equals(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Clips must stay inside the experiment.");
        EnsureFolder(destination);
        bool chest = library.poses[0].approved.Any(b => b.bone == HumanBodyBones.Chest);
        var idle = library.idleMuscles;
        var enter = library.poses[0].muscles; var hold = library.poses[1].muscles;
        var shot = library.poses[2].muscles; var exit = library.poses[3].muscles;
        for (int phase = 0; phase < 4; phase++)
        {
            string path = destination + "/Staff" + StaffCombatStancePrototype.Phases[phase] + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            Undo.RegisterCompleteObjectUndo(clip, "Update experimental staff clip");
            clip.ClearCurves(); clip.name = "Staff" + StaffCombatStancePrototype.Phases[phase]; clip.frameRate = 60;
            int count = Mathf.CeilToInt(StaffCombatStancePrototype.Durations[phase] * 60) + 1;
            for (int muscle = 0; muscle < HumanTrait.MuscleCount; muscle++)
            {
                if (!Included(HumanTrait.MuscleName[muscle], chest)) continue;
                var keys = new Keyframe[count];
                for (int frame = 0; frame < count; frame++)
                {
                    float t = (float)frame / (count - 1), split = phase == 0 ? .65f : .5f;
                    float start, middle, end;
                    if (phase == 0) { start = idle[muscle]; middle = enter[muscle]; end = hold[muscle]; }
                    else if (phase == 1) { start = middle = end = hold[muscle]; }
                    else if (phase == 2) { start = end = hold[muscle]; middle = shot[muscle]; }
                    else { start = hold[muscle]; middle = exit[muscle]; end = idle[muscle]; }
                    float value = t <= split ? Mathf.Lerp(start, middle, Mathf.SmoothStep(0, 1, t / split)) :
                        Mathf.Lerp(middle, end, Mathf.SmoothStep(0, 1, (t - split) / (1 - split)));
                    keys[frame] = new Keyframe(t * StaffCombatStancePrototype.Durations[phase], value);
                }
                clip.SetCurve("", typeof(Animator), Binding(HumanTrait.MuscleName[muscle]), new AnimationCurve(keys));
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = phase == 1; settings.loopBlend = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings); AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
            EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip);
            BakeStaffRotation(library, phase, destination);
        }
    }
    public static Quaternion ValidRotation(Quaternion q) => Quaternion.Dot(q, q) < .00001f ? Quaternion.identity : q.normalized;
    public static string StaffRotationPath(string destination, int phase) => destination + "/Staff" +
        StaffCombatStancePrototype.Phases[phase] + "StaffRotation.anim";
    private static void BakeStaffRotation(StaffPoseLibrary library, int phase, string destination)
    {
        string path = StaffRotationPath(destination, phase);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        Undo.RegisterCompleteObjectUndo(clip, "Update experimental staff rotation");
        clip.ClearCurves(); clip.name = "Staff" + StaffCombatStancePrototype.Phases[phase] + "StaffRotation";
        clip.frameRate = 60;
        Quaternion hold = ValidRotation(library.poses[1].staffApproved);
        Quaternion start = phase == 0 ? Quaternion.identity : hold;
        Quaternion middle = ValidRotation(library.poses[phase].staffApproved);
        Quaternion end = phase == 3 ? Quaternion.identity : hold;
        Vector3 holdPosition = library.poses[1].staffPositionApproved;
        Vector3 startPosition = phase == 0 ? Vector3.zero : holdPosition;
        Vector3 middlePosition = library.poses[phase].staffPositionApproved;
        Vector3 endPosition = phase == 3 ? Vector3.zero : holdPosition;
        int count = Mathf.CeilToInt(StaffCombatStancePrototype.Durations[phase] * 60) + 1;
        var curves = new AnimationCurve[4]; for (int i = 0; i < 4; i++) curves[i] = new AnimationCurve();
        var positions = new AnimationCurve[3]; for (int i = 0; i < 3; i++) positions[i] = new AnimationCurve();
        Quaternion previous = start;
        for (int frame = 0; frame < count; frame++)
        {
            float t = (float)frame / (count - 1), split = phase == 0 ? .65f : .5f;
            Quaternion q = t <= split ? Quaternion.Slerp(start, middle, Mathf.SmoothStep(0, 1, t / split)) :
                Quaternion.Slerp(middle, end, Mathf.SmoothStep(0, 1, (t - split) / (1 - split)));
            if (Quaternion.Dot(previous, q) < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            for (int axis = 0; axis < 4; axis++) curves[axis].AddKey(new Keyframe(t * StaffCombatStancePrototype.Durations[phase], q[axis]));
            Vector3 position = t <= split ? Vector3.Lerp(startPosition, middlePosition, Mathf.SmoothStep(0, 1, t / split)) :
                Vector3.Lerp(middlePosition, endPosition, Mathf.SmoothStep(0, 1, (t - split) / (1 - split)));
            for (int axis = 0; axis < 3; axis++) positions[axis].AddKey(new Keyframe(t * StaffCombatStancePrototype.Durations[phase], position[axis]));
            previous = q;
        }
        for (int axis = 0; axis < 4; axis++) clip.SetCurve("", typeof(Transform), "m_LocalRotation." + "xyzw"[axis], curves[axis]);
        for (int axis = 0; axis < 3; axis++) clip.SetCurve("", typeof(Transform), "m_LocalPosition." + "xyz"[axis], positions[axis]);
        clip.EnsureQuaternionContinuity();
        var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = phase == 1;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip);
    }
    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = path.Substring(0, path.LastIndexOf('/'));
        EnsureFolder(parent); AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
    }
}

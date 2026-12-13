using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MageRunPoseAuthoring
{
    public const string Folder = "Assets/Experiments/StaffCombatStance/RunPose";
    public const string ProfilePath = Folder + "/Resources/MageRunPose.asset";
    public const string DraftPath = Folder + "/RunPoseDraft.asset";
    public static string ClipPath => AssetDatabase.GetAssetPath(SourceClip());
    public static AnimationClip SourceClip()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(MixamoPlayerSetup.ControllerPath);
        var blend = controller.layers[0].stateMachine.states.Single(s => s.state.name == "Locomotion").state.motion as BlendTree;
        var clip = blend?.children.Single(c => Mathf.Abs(c.position.x) < .001f && c.position.y > 3).motion as AnimationClip;
        if (clip == null) throw new InvalidOperationException("O controller não contém um clip de corrida frontal.");
        return clip;
    }
    public static readonly HumanBodyBones[] Bones = {
        HumanBodyBones.Spine, HumanBodyBones.Neck, HumanBodyBones.Head,
        HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder,
        HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
        HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
        HumanBodyBones.LeftHand, HumanBodyBones.RightHand
    };
    public static MageRunPoseProfile Profile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<MageRunPoseProfile>(ProfilePath);
        var source = SourceClip();
        if (profile != null)
        {
            if (profile.runClip != source) { profile.runClip = source; EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile); }
            return profile;
        }
        Directory.CreateDirectory(Folder + "/Resources"); AssetDatabase.Refresh();
        profile = ScriptableObject.CreateInstance<MageRunPoseProfile>();
        profile.runClip = source;
        profile.pose = Neutral(); AssetDatabase.CreateAsset(profile, ProfilePath); return profile;
    }
    public static MageRunPoseData Neutral() => new MageRunPoseData {
        bones = Bones.Select(b => new MageRunBoneOffset { bone = b }).ToArray()
    };
    public static MageRunPoseDraft Draft()
    {
        var profile = Profile();
        var draft = AssetDatabase.LoadAssetAtPath<MageRunPoseDraft>(DraftPath);
        if (draft != null) return draft;
        draft = ScriptableObject.CreateInstance<MageRunPoseDraft>(); draft.pose = profile.pose.Copy();
        AssetDatabase.CreateAsset(draft, DraftPath); return draft;
    }
    public static void Publish(MageRunPoseDraft draft, MageRunPoseProfile profile)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        Undo.RecordObject(profile, "Apply run pose"); profile.pose = draft.pose.Copy();
        EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile); AssetDatabase.SaveAssetIfDirty(draft);
    }
}

// A visual-only clone with the current school equipment and no player controller.
public sealed class MageRunPoseSession : IDisposable
{
    public readonly GameObject Actor;
    public readonly Animator Animator;
    public readonly Transform Staff;
    public readonly Vector3 StaffPosition;
    public readonly Quaternion StaffRotation;
    public readonly MageCapeSimulation Cape;
    public MageRunPoseSession(Scene scene, MageSchool school)
    {
        Actor = StaffPoseAuthoring.CreateRig(); Actor.name = "Corrida — prévia isolada";
        SceneManager.MoveGameObjectToScene(Actor, scene);
        Animator = Actor.GetComponentInChildren<Animator>();
        foreach (var marker in Actor.GetComponentsInChildren<PlayerStaffVisual>(true)) marker.gameObject.SetActive(false);
        var map = Animator.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        var specialization = AssetDatabase.LoadAssetAtPath<MageSpecializationData>("Assets/Combat/Specializations/" + school + "Mage.asset");
        var robe = UnityEngine.Object.Instantiate(specialization.robe, Animator.transform, false);
        foreach (var bone in robe.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("DEF-CAPE_")).ToArray())
        {
            if (!bone.parent.name.StartsWith("DEF-CAPE_")) bone.SetParent(map[bone.parent.name], false);
            map[bone.name] = bone;
        }
        foreach (var skin in Animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!skin.transform.IsChildOf(robe.transform)) { skin.enabled = false; continue; }
            skin.bones = skin.bones.Select(b => map[b.name]).ToArray();
            if (skin.rootBone != null) skin.rootBone = map[skin.rootBone.name];
        }
        foreach (var extra in robe.GetComponentsInChildren<Animator>()) extra.enabled = false;
        Cape = robe.GetComponent<MageCapeSimulation>(); if (Cape != null) Cape.Bind(Animator);
        var staff = specialization.staff;
        Staff = UnityEngine.Object.Instantiate(staff.visual, Animator.GetBoneTransform(staff.hand), false).transform;
        Staff.localPosition = staff.localPosition; Staff.localRotation = Quaternion.Euler(staff.localEulerAngles); Staff.localScale = staff.localScale;
        StaffPosition = Staff.localPosition; StaffRotation = Staff.localRotation;
        // The isolated scene has no environment lights of its own.
        AddLight("Luz principal da prévia", new Vector3(35, 155, 0), 1.6f);
        AddLight("Luz de preenchimento da prévia", new Vector3(20, -30, 0), .65f);
    }
    private void AddLight(string name, Vector3 angles, float intensity)
    {
        var node = new GameObject(name); node.transform.SetParent(Actor.transform, false);
        node.transform.rotation = Quaternion.Euler(angles);
        var light = node.AddComponent<Light>(); light.type = LightType.Directional;
        light.intensity = intensity; light.shadows = LightShadows.None;
    }
    public void Sample(AnimationClip clip, float normalizedTime, MageRunPoseData pose, float dt = 0)
    {
        StaffPoseAuthoring.Sample(Animator, clip, normalizedTime * clip.length, false);
        pose.ApplyBones(Animator, 1);
        Staff.localPosition = StaffPosition + pose.staffPosition;
        Staff.localRotation = StaffRotation * pose.staffRotation;
        if (Cape != null) { if (dt > 0) Cape.Simulate(dt); else Cape.ResetSimulation(); }
    }
    public void Dispose() { if (Actor != null) UnityEngine.Object.DestroyImmediate(Actor); }
}

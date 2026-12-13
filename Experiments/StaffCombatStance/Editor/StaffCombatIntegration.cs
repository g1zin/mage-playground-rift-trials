using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class StaffCombatIntegration
{
    public const string Production = "Assets/Characters/Mixamo/StaffCombat";
    public const string DataPath = "Assets/Combat/Animations/Resources/StaffCombatAnimations.asset";
    [MenuItem("Tools/Player/Staff Combat Stance/Publish Approved Attack Animation")]
    public static void Publish()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        var library = StaffPoseAuthoring.LoadOrCreate();
        StaffPoseAuthoring.Bake(library);
        StaffPoseAuthoring.EnsureFolder(Production);
        StaffPoseAuthoring.EnsureFolder("Assets/Combat/Animations/Resources");
        var data = AssetDatabase.LoadAssetAtPath<StaffCombatAnimationSet>(DataPath);
        if (data == null) { data = ScriptableObject.CreateInstance<StaffCombatAnimationSet>(); AssetDatabase.CreateAsset(data, DataPath); }
        data.body = new AnimationClip[4]; data.staff = new AnimationClip[4];
        for (int i = 0; i < 4; i++)
        {
            data.body[i] = Copy(StaffPoseAuthoring.Folder + "/Staff" + StaffCombatStancePrototype.Phases[i] + ".anim");
            data.staff[i] = Copy(StaffPoseAuthoring.StaffRotationPath(StaffPoseAuthoring.Folder, i));
        }
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(MixamoPlayerSetup.ControllerPath);
        string backup = StaffPoseAuthoring.Folder + "/IntegrationBackup";
        StaffPoseAuthoring.EnsureFolder(backup);
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(backup + "/PlayerAnimations.controller") == null)
            AssetDatabase.CopyAsset(MixamoPlayerSetup.ControllerPath, backup + "/PlayerAnimations.controller");
        string maskPath = Production + "/StaffUpperBody.mask";
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
        if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, maskPath); }
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, i == (int)AvatarMaskBodyPart.Body ||
                i == (int)AvatarMaskBodyPart.LeftArm || i == (int)AvatarMaskBodyPart.RightArm ||
                i == (int)AvatarMaskBodyPart.LeftFingers || i == (int)AvatarMaskBodyPart.RightFingers);
        int index = Array.FindIndex(controller.layers, l => l.name == "Staff Combat");
        if (index < 0)
        {
            controller.AddLayer("Staff Combat");
            var ordered = controller.layers.ToList(); var added = ordered.Last(); ordered.RemoveAt(ordered.Count - 1);
            index = ordered.FindIndex(l => l.name == "Damage Reaction"); if (index < 0) index = ordered.Count;
            ordered.Insert(index, added); controller.layers = ordered.ToArray();
        }
        var layers = controller.layers;
        layers[index].avatarMask = mask; layers[index].defaultWeight = 0;
        layers[index].blendingMode = AnimatorLayerBlendingMode.Override; controller.layers = layers;
        var machine = layers[index].stateMachine;
        var empty = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Empty") ?? machine.AddState("Empty");
        empty.writeDefaultValues = false; machine.defaultState = empty;
        for (int i = 0; i < 4; i++)
        {
            string name = "Staff" + StaffCombatStancePrototype.Phases[i];
            var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name);
            state.motion = data.body[i]; state.speed = 1; state.mirror = false; state.writeDefaultValues = false; state.iKOnFeet = false;
            EditorUtility.SetDirty(state);
        }
        EditorUtility.SetDirty(data); EditorUtility.SetDirty(mask); EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(data); AssetDatabase.SaveAssetIfDirty(mask); AssetDatabase.SaveAssetIfDirty(controller);
        Debug.Log("Published approved Staff Combat poses for all three basic attacks. Drafts excluded; gameplay timings unchanged.");
    }
    private static AnimationClip Copy(string source)
    {
        var original = AssetDatabase.LoadAssetAtPath<AnimationClip>(source);
        string path = Production + "/" + original.name + ".anim";
        var result = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (result == null) { result = UnityEngine.Object.Instantiate(original); AssetDatabase.CreateAsset(result, path); }
        else EditorUtility.CopySerialized(original, result);
        EditorUtility.SetDirty(result); AssetDatabase.SaveAssetIfDirty(result); return result;
    }
}

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class StaffCombatIntegrationValidation
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    [MenuItem("Tools/Player/Staff Combat Stance/Validate Published Animation")]
    public static void Assets()
    {
        int checks = 0;
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
        bool SameMotion(Motion a, Motion b)
        {
            if (a == b) return true;
            if (a is BlendTree x && b is BlendTree y)
                return x.blendType == y.blendType && x.blendParameter == y.blendParameter && x.blendParameterY == y.blendParameterY &&
                    x.children.Length == y.children.Length && x.children.Select((c, i) => SameMotion(c.motion, y.children[i].motion) &&
                        c.threshold == y.children[i].threshold && c.position == y.children[i].position && c.timeScale == y.children[i].timeScale).All(v => v);
            return false;
        }
        var data = Resources.Load<StaffCombatAnimationSet>("StaffCombatAnimations");
        Check(data != null && data.body.Length == 4 && data.staff.Length == 4, "Published data");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(MixamoPlayerSetup.ControllerPath);
        var layer = controller.layers.Single(l => l.name == "Staff Combat");
        Check(layer.defaultWeight == 0 && layer.blendingMode == AnimatorLayerBlendingMode.Override, "Idle unaffected by default");
        Check(!layer.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg) &&
            !layer.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg) &&
            !layer.avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Root), "Locomotion/root excluded");
        Check(Array.FindIndex(controller.layers, l => l.name == "Damage Reaction") >
            Array.FindIndex(controller.layers, l => l.name == "Staff Combat"), "Damage retains priority");
        for (int i = 0; i < 4; i++)
        {
            var state = layer.stateMachine.states.Single(s => s.state.name == "Staff" + StaffCombatStancePrototype.Phases[i]).state;
            Check(state.motion == data.body[i] && state.speed == 1 && !state.mirror, "Published state " + i);
            Check(data.body[i].humanMotion && AnimationUtility.GetAnimationEvents(data.body[i]).Length == 0, "Humanoid without gameplay events " + i);
            Check(AnimationUtility.GetCurveBindings(data.body[i]).All(b => b.type == typeof(Animator) && StaffPoseAuthoring.AllowedBinding(b.propertyName)), "Upper body only " + i);
            Check(AnimationUtility.GetCurveBindings(data.staff[i]).All(b => b.type == typeof(Transform) && b.path == "" &&
                (b.propertyName.StartsWith("m_LocalPosition.") || b.propertyName.StartsWith("m_LocalRotation."))), "Staff offset only " + i);
        }
        var backup = AssetDatabase.LoadAssetAtPath<AnimatorController>(StaffPoseAuthoring.Folder + "/IntegrationBackup/PlayerAnimations.controller");
        foreach (var oldLayer in backup.layers)
        {
            var current = controller.layers.Single(l => l.name == oldLayer.name);
            Check(current.avatarMask == oldLayer.avatarMask && current.defaultWeight == oldLayer.defaultWeight, "Original layer preserved " + oldLayer.name);
            foreach (var oldState in oldLayer.stateMachine.states)
                Check(SameMotion(current.stateMachine.states.Single(s => s.state.name == oldState.state.name).state.motion, oldState.state.motion),
                    "Original motion preserved " + oldState.state.name);
        }
        Check(!EditorUtility.scriptCompilationFailed, "Compilation");
        Directory.CreateDirectory(StaffPoseAuthoring.Folder + "/Reports");
        File.WriteAllText(StaffPoseAuthoring.Folder + "/Reports/IntegrationAssets.txt", checks + " asset checks passed.");
        Debug.Log("Staff integration: " + checks + " asset checks passed.");
    }

    // Runs in actual Play Mode against the real player and event subscriptions.
    // Advances only visual phases manually; does not spawn projectiles or change skill statistics.
    public static void Runtime()
    {
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play Mode first.");
        var driver = UnityEngine.Object.FindFirstObjectByType<PlayerLocomotionAnimator>();
        var caster = driver.GetComponent<PlayerSpellCaster>();
        var animator = driver.GetComponentInChildren<Animator>();
        int checks = 0;
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
        object Call(string method, params object[] args) => typeof(PlayerLocomotionAnimator).GetMethod(method, Flags).Invoke(driver, args);
        int Phase() => (int)typeof(PlayerLocomotionAnimator).GetField("staffPhase", Flags).GetValue(driver);
        void Emit(string name) => ((Action)typeof(PlayerSpellCaster).GetField(name, Flags).GetValue(caster))?.Invoke();
        string[] names = { "pendingCast", "pendingIce", "pendingArcane" };
        var fields = names.Select(n => typeof(PlayerSpellCaster).GetField(n, Flags)).ToArray();
        var original = fields.Select(f => f.GetValue(caster)).ToArray();
        float previousScale = Time.timeScale;
        try
        {
            Time.timeScale = 0;
            int layer = animator.GetLayerIndex("Staff Combat");
            Check(layer >= 0, "Runtime layer");
            float fireDelay = driver.FireHoldDelay, iceDelay = driver.IceHoldDelay;
            foreach (string school in new[] { "Fire", "Ice", "Arcane" })
            {
                fields[0].SetValue(caster, true); fields[1].SetValue(caster, school == "Ice"); fields[2].SetValue(caster, school == "Arcane");
                Emit(school == "Ice" ? "IceCastStarted" : "CastStarted");
                Check(Phase() == 0, school + " enters through existing event");
                animator.Update(.4f); Call("UpdateStaffStance", .4f); animator.Update(.1f); Call("ApplyStaffAttachment");
                Check(Phase() == 1 && animator.GetCurrentAnimatorStateInfo(layer).IsName("StaffHold"), school + " holds");
                Call("UpdateStaffStance", 10f);
                Check(Phase() == 1, school + " sustained charge");
                Emit(school == "Ice" ? "IceReleased" : "FireReleased");
                Check(Phase() == 2, school + " release event triggers Shot");
                fields[0].SetValue(caster, false); fields[1].SetValue(caster, false); fields[2].SetValue(caster, false);
                Call("UpdateStaffStance", .3f); animator.Update(.1f); Call("ApplyStaffAttachment");
                Check(Phase() == 3, school + " recovery");
                Call("UpdateStaffStance", .22f);
                Check(animator.GetLayerWeight(layer) > 0 && animator.GetLayerWeight(layer) < 1, school + " fades back into current locomotion");
                Call("UpdateStaffStance", .4f);
                Check(Phase() == -1 && animator.GetLayerWeight(layer) == 0, school + " returns to locomotion");
                fields[0].SetValue(caster, true); Emit("CastStarted"); Emit("CastCancelled");
                Check(Phase() == -1, school + " cancellation");
            }
            fields[0].SetValue(caster, true); Emit("CastStarted"); driver.PlayDeath();
            Check(Phase() == -1, "Death cancels stance");
            Check(driver.FireHoldDelay == fireDelay && driver.IceHoldDelay == iceDelay, "Gameplay hold delays unchanged");
            File.WriteAllText(StaffPoseAuthoring.Folder + "/Reports/IntegrationPlayMode.txt",
                checks + " checks passed in actual Play Mode using real player event subscriptions and manually advanced visual phases.\nManual mouse input, sustained gameplay and all three selected character cosmetics still need visual review.");
            Debug.Log("Staff integration: " + checks + " Play Mode checks passed.");
        }
        finally
        {
            Call("CancelCast");
            for (int i = 0; i < fields.Length; i++) fields[i].SetValue(caster, original[i]);
            Time.timeScale = previousScale;
        }
    }
}

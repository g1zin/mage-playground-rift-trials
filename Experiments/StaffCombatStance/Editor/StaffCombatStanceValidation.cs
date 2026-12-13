using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class StaffCombatStanceValidation
{
    [MenuItem("Tools/Player/Staff Combat Stance/Validate Isolated Prototype")]
    public static string Run()
    {
        var lines = new List<string>();
        StaffCombatStancePreview window = null;
        void Check(bool ok, string name) { lines.Add((ok ? "PASS: " : "FAIL: ") + name); }
        try
        {
            var clips = StaffCombatStancePrototype.Phases.Select(p => AssetDatabase.LoadAssetAtPath<AnimationClip>(
                StaffCombatStancePrototype.Folder + "/Staff" + p + ".anim")).ToArray();
            Check(clips.All(c => c != null && c.humanMotion), "Four generated Humanoid clips");
            Check(clips.All(c => AnimationUtility.GetAnimationEvents(c).Length == 0), "No gameplay Animation Events");
            Check(clips.All(c => AnimationUtility.GetCurveBindings(c).All(b => StaffPoseAuthoring.AllowedBinding(b.propertyName))),
                "Only editable upper-body channels; no root or leg curves");
            foreach (var pair in new[] { (0, true, 1, false), (1, true, 2, false), (2, true, 1, false), (1, true, 3, false), (3, true, 0, false) })
            {
                float max = 0;
                foreach (var b in AnimationUtility.GetCurveBindings(clips[pair.Item1]))
                {
                    var first = AnimationUtility.GetEditorCurve(clips[pair.Item1], b);
                    var second = AnimationUtility.GetEditorCurve(clips[pair.Item3], b);
                    max = Mathf.Max(max, Mathf.Abs(first.Evaluate(pair.Item2 ? clips[pair.Item1].length : 0) - second.Evaluate(pair.Item4 ? clips[pair.Item3].length : 0)));
                }
                Check(max < .001f, "Curve continuity " + clips[pair.Item1].name + " -> " + clips[pair.Item3].name + "; max=" + max);
            }
            window = ScriptableObject.CreateInstance<StaffCombatStancePreview>();
            var texture = window.Capture(.9999f, false, 0, 35); UnityEngine.Object.DestroyImmediate(texture);
            Vector3 idle = window.HandPosition; Quaternion idleRotation = window.HandRotation;
            window.Sample(1f);
            float position = Vector3.Distance(idle, window.HandPosition), rotation = Quaternion.Angle(idleRotation, window.HandRotation);
            Check(position < .02f && rotation < 5f, "Idle -> Enter continuity: hand delta=" + position + "; degrees=" + rotation);
            window.Sample(4.0799f); var exit = window.HandPosition;
            window.Sample(4.0801f);
            Check(Vector3.Distance(exit, window.HandPosition) < .02f, "Exit -> locomotion continuity");
            float stationary = 0, walking = 0, extension = 0;
            foreach (bool walk in new[] { false, true })
            {
                texture = window.Capture(1.4f, walk, 0, 35); UnityEngine.Object.DestroyImmediate(texture);
                for (float t = 1.4f; t < 2.7f; t += .05f)
                {
                    window.Sample(t); extension = Mathf.Max(extension, window.Extension);
                    if (walk) walking = Mathf.Max(walking, window.AimError); else stationary = Mathf.Max(stationary, window.AimError);
                }
            }
            Check(stationary < 5f, "Standing hold aim error <=5 degrees: " + stationary);
            Check(walking < 15f, "Walking hold aim error <=15 degrees: " + walking);
            Check(extension < .97f, "Arm remains bent: maximum extension ratio=" + extension);
            Check(!EditorUtility.scriptCompilationFailed, "No script compilation errors");
        }
        catch (Exception e) { lines.Add("FAIL: " + e); }
        finally { if (window != null) UnityEngine.Object.DestroyImmediate(window); }
        Directory.CreateDirectory(StaffCombatStancePrototype.Folder + "/Reports");
        File.WriteAllLines(StaffCombatStancePrototype.Folder + "/Reports/Validation.txt", lines);
        return string.Join("\n", lines);
    }
}

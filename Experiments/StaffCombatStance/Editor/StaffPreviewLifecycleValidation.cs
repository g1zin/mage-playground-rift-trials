using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public static class StaffPreviewLifecycleValidation
{
    [MenuItem("Tools/Player/Staff Combat Stance/Validate Preview Lifecycle")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        var window = EditorWindow.GetWindow<StaffCombatStancePreview>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        int count = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); count++; }
        window.Sample(1.6f);
        Check(window.HasPreviewGraph, "Initial graph");
        var field = typeof(StaffCombatStancePreview).GetField("graph", flags);
        ((PlayableGraph)field.GetValue(window)).Destroy();
        window.Sample(1.6f);
        Check(window.HasPreviewGraph, "Recover externally destroyed graph while renderer remains allocated");
        var graph = (PlayableGraph)field.GetValue(window);
        var actionField = typeof(StaffCombatStancePreview).GetField("actionClip", flags);
        graph.DestroyPlayable((AnimationClipPlayable)actionField.GetValue(window));
        window.Sample(1.6f);
        Check(((AnimationClipPlayable)actionField.GetValue(window)).IsValid(), "Recover destroyed action in same phase");
        window.Sample(.2f);
        Check(!((AnimationClipPlayable)actionField.GetValue(window)).IsValid(), "Clear obsolete action handle in Idle");
        window.Sample(1.6f);
        Check(((AnimationClipPlayable)actionField.GetValue(window)).IsValid(), "Re-enter Hold after Idle");
        var actorField = typeof(StaffCombatStancePreview).GetField("actor", flags);
        UnityEngine.Object.DestroyImmediate((GameObject)actorField.GetValue(window));
        window.Sample(1.6f);
        Check((GameObject)actorField.GetValue(window) != null, "Recover destroyed preview actor");
        var dispose = typeof(StaffCombatStancePreview).GetMethod("Dispose", flags);
        dispose.Invoke(window, null); dispose.Invoke(window, null);
        Check(!window.HasPreviewGraph, "Repeated cleanup safe");
        window.Sample(1.6f);
        Check(window.HasPreviewGraph, "Resume after cleanup");
        Directory.CreateDirectory(StaffPoseAuthoring.Folder + "/Reports");
        File.WriteAllText(StaffPoseAuthoring.Folder + "/Reports/PreviewLifecycle.txt", count + " targeted Editor lifecycle checks passed.");
        Debug.Log("Staff preview lifecycle: " + count + " checks passed.");
    }
}

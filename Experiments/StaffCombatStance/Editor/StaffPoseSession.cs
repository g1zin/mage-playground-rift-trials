using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Owns only a disposable clone; never instantiates a player gameplay component.
public sealed class StaffPoseSession : IDisposable
{
    public readonly GameObject Actor;
    public readonly Animator Animator;
    public readonly StaffPoseLibrary Library;
    public int Phase { get; private set; }
    private GameObject initialStaff, equipped;
    private readonly Vector3 initialStaffPosition, initialStaffScale;
    private readonly Quaternion initialStaffRotation;
    private Transform grip;
    private Vector3 gripPosition, gripScale;
    private Quaternion gripRotation;
    public Transform Staff => grip;
    public Vector3 StaffPositionOffset => grip.localPosition - gripPosition;
    private Vector3 SavedStaffPosition => Library.poses[Phase].hasDraft ?
        Library.poses[Phase].staffPositionDraft : Library.poses[Phase].staffPositionApproved;
    public Quaternion StaffOffset => Quaternion.Inverse(gripRotation) * grip.localRotation;
    private Quaternion SavedStaffOffset => Library.poses[Phase].hasDraft ?
        Library.poses[Phase].staffDraft : Library.poses[Phase].staffApproved;
    private readonly Dictionary<Transform, (Vector3 position, Vector3 scale, Quaternion rotation)> locked = new();

    public StaffPoseSession(Scene scene, StaffPoseLibrary library, int phase, int staff)
    {
        Library = library; Actor = StaffPoseAuthoring.CreateRig();
        SceneManager.MoveGameObjectToScene(Actor, scene);
        Animator = Actor.GetComponentInChildren<Animator>();
        initialStaff = Actor.GetComponentInChildren<PlayerStaffVisual>(true).gameObject;
        initialStaffPosition = initialStaff.transform.localPosition;
        initialStaffRotation = initialStaff.transform.localRotation;
        initialStaffScale = initialStaff.transform.localScale;
        Phase = phase; StaffPoseAuthoring.LoadPose(Animator, Library, Phase);
        Equip(staff); RememberLocks();
    }
    public void Equip(int index)
    {
        if (equipped != null) UnityEngine.Object.DestroyImmediate(equipped);
        initialStaff.SetActive(index == 0); grip = initialStaff.transform;
        grip.localPosition = initialStaffPosition; grip.localRotation = initialStaffRotation; grip.localScale = initialStaffScale;
        if (index > 0)
        {
            var paths = AssetDatabase.FindAssets("t:EpicStaffData").Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
            if (index > paths.Length) throw new InvalidOperationException("Epic staff unavailable.");
            var data = AssetDatabase.LoadAssetAtPath<EpicStaffData>(paths[index - 1]);
            equipped = UnityEngine.Object.Instantiate(data.visual, Animator.GetBoneTransform(data.hand), false);
            grip = equipped.transform; grip.localPosition = data.localPosition;
            grip.localRotation = Quaternion.Euler(data.localEulerAngles); grip.localScale = data.localScale;
        }
        gripPosition = grip.localPosition; gripRotation = grip.localRotation; gripScale = grip.localScale;
        grip.localRotation = gripRotation * StaffPoseAuthoring.ValidRotation(SavedStaffOffset);
        grip.localPosition = gripPosition + SavedStaffPosition;
        RememberLocks();
    }
    private void RememberLocks()
    {
        locked.Clear();
        foreach (var t in Actor.GetComponentsInChildren<Transform>(true))
            locked[t] = (t.localPosition, t.localScale, t.localRotation);
    }
    public void EnforceLocks()
    {
        Animator.enabled = false;
        var editable = StaffPoseAuthoring.Bones.Select(Animator.GetBoneTransform).Where(t => t != null).ToArray();
        foreach (var pair in locked)
        {
            if (pair.Key == null) continue;
            if (pair.Key != grip) pair.Key.localPosition = pair.Value.position;
            pair.Key.localScale = pair.Value.scale;
            if (pair.Key != grip && !editable.Contains(pair.Key)) pair.Key.localRotation = pair.Value.rotation;
        }
        grip.localScale = gripScale;
    }
    public void CaptureDraft(bool undo = true)
    {
        EnforceLocks();
        var current = StaffPoseAuthoring.Capture(Animator);
        var pose = Library.poses[Phase]; var previous = pose.hasDraft ? pose.draft : pose.approved;
        if (Vector3.Distance(StaffPositionOffset, SavedStaffPosition) < .000001f &&
            Quaternion.Angle(StaffOffset, StaffPoseAuthoring.ValidRotation(SavedStaffOffset)) < .001f &&
            current.Length == previous.Length && current.All(v => previous.Any(p => p.bone == v.bone && Quaternion.Angle(p.localRotation, v.localRotation) < .001f))) return;
        if (undo) Undo.RecordObject(Library, "Edit staff pose draft");
        StaffPoseAuthoring.Draft(Animator, Library, Phase);
        pose.staffDraft = StaffOffset;
        pose.staffPositionDraft = StaffPositionOffset;
    }
    public void Flush() { CaptureDraft(false); AssetDatabase.SaveAssetIfDirty(Library); }
    public void SwitchPhase(int phase)
    {
        Flush(); Phase = phase; Reload();
    }
    public void Reload()
    {
        StaffPoseAuthoring.LoadPose(Animator, Library, Phase);
        grip.localRotation = gripRotation * StaffPoseAuthoring.ValidRotation(SavedStaffOffset);
        grip.localPosition = gripPosition + SavedStaffPosition;
        RememberLocks();
    }
    public void Save()
    {
        EnforceLocks(); CaptureDraft();
        StaffPoseAuthoring.Approve(Animator, Library, Phase);
    }
    public void RestoreOriginal()
    {
        Undo.RecordObject(Library, "Restore original staff pose draft");
        var pose = Library.poses[Phase]; pose.draft = StaffPoseAuthoring.Copy(pose.original); pose.hasDraft = true;
        pose.staffDraft = Quaternion.identity;
        pose.staffPositionDraft = Vector3.zero;
        EditorUtility.SetDirty(Library); Reload(); AssetDatabase.SaveAssetIfDirty(Library);
    }
    public void CopySavedPoseFrom(int sourcePhase)
    {
        if (sourcePhase < 0 || sourcePhase >= Library.poses.Length)
            throw new ArgumentOutOfRangeException(nameof(sourcePhase));
        if (sourcePhase == Phase) return;
        Flush();
        Undo.RecordObject(Library, "Copy saved staff pose");
        var source = Library.poses[sourcePhase];
        var destination = Library.poses[Phase];
        destination.draft = StaffPoseAuthoring.Copy(source.approved);
        destination.staffDraft = StaffPoseAuthoring.ValidRotation(source.staffApproved);
        destination.staffPositionDraft = source.staffPositionApproved;
        destination.hasDraft = true;
        EditorUtility.SetDirty(Library);
        Reload(); AssetDatabase.SaveAssetIfDirty(Library);
    }
    public void RevertToSaved()
    {
        Undo.RecordObject(Library, "Revert staff pose draft");
        var pose = Library.poses[Phase]; pose.hasDraft = false; pose.draft = StaffPoseAuthoring.Copy(pose.approved);
        pose.staffDraft = pose.staffApproved;
        pose.staffPositionDraft = pose.staffPositionApproved;
        EditorUtility.SetDirty(Library); Reload(); AssetDatabase.SaveAssetIfDirty(Library);
    }
    public void Dispose()
    {
        Flush(); if (Actor != null) UnityEngine.Object.DestroyImmediate(Actor);
    }
}

public sealed class StaffPoseStage : PreviewSceneStage
{
    [NonSerialized] public StaffCombatStancePreview owner;
    [NonSerialized] public StaffPoseSession session;
    [NonSerialized] public StaffPoseLibrary library;
    public int phase, staff;
    protected override GUIContent CreateHeaderContent() => new("Staff Pose — Experimental");
    protected override bool OnOpenStage()
    {
        if (!base.OnOpenStage()) return false;
        session = new StaffPoseSession(scene, library, phase, staff);
        return true;
    }
    protected override void OnCloseStage()
    {
        session?.Dispose(); session = null;
        if (owner != null) owner.PoseStageClosed(this);
        base.OnCloseStage();
    }
}

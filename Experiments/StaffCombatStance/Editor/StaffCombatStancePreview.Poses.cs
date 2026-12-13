using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed partial class StaffCombatStancePreview
{
    [SerializeField] private int selectedPosePhase;
    [SerializeField] private HumanBodyBones selectedPoseBone = HumanBodyBones.RightUpperArm;
    [SerializeField] private bool selectedStaff;
    [SerializeField] private bool moveStaff;
    [SerializeField] private int copyPoseSource = 1;
    private Transform SelectedPoseTransform => selectedStaff ? poseStage.session.Staff :
        poseStage.session.Animator.GetBoneTransform(selectedPoseBone);
    private StaffPoseStage poseStage;
    private StaffPoseLibrary poseLibrary;
    private Vector2 poseScroll;
    private bool previousToolsHidden;
    private UnityEngine.Object[] previousSelection;
    public bool IsEditingPose => poseStage != null && poseStage.session != null;

    private void EnablePoseEditor()
    {
        SceneView.duringSceneGui += PoseSceneGUI;
        Undo.undoRedoPerformed += PoseUndo;
        AssemblyReloadEvents.beforeAssemblyReload += SuspendPosePreview;
        EditorApplication.playModeStateChanged += PosePlayMode;
    }
    private void DisablePoseEditor()
    {
        LeavePoseMode();
        SceneView.duringSceneGui -= PoseSceneGUI; Undo.undoRedoPerformed -= PoseUndo;
        AssemblyReloadEvents.beforeAssemblyReload -= SuspendPosePreview;
        EditorApplication.playModeStateChanged -= PosePlayMode;
    }
    private void SuspendPosePreview() { LeavePoseMode(); Dispose(); }
    private void PosePlayMode(PlayModeStateChange change)
    {
        // Dispose on both sides of the transition, including configurations
        // where Unity's domain reload is disabled.
        SuspendPosePreview(); last = EditorApplication.timeSinceStartup; Repaint();
    }
    private void PoseUndo()
    {
        if (IsEditingPose) poseStage.session.Reload();
        Dispose(); SceneView.RepaintAll(); Repaint();
    }
    public void BeginPoseMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before editing poses.");
        if (IsEditingPose) return;
        poseLibrary = StaffPoseAuthoring.LoadOrCreate();
        previousToolsHidden = Tools.hidden; previousSelection = Selection.objects;
        playing = false; Dispose();
        poseStage = CreateInstance<StaffPoseStage>();
        poseStage.owner = this; poseStage.library = poseLibrary; poseStage.phase = selectedPosePhase; poseStage.staff = staffIndex;
        StageUtility.GoToStage(poseStage, true); Tools.hidden = true;
        SelectPoseBone(selectedPoseBone);
        FramePose(); Repaint();
    }
    private void LeavePoseMode()
    {
        if (poseStage == null) return;
        poseStage.session?.Flush();
        if (StageUtility.GetCurrentStage() == poseStage) StageUtility.GoBackToPreviousStage();
        else { poseStage.session?.Dispose(); poseStage.session = null; PoseStageClosed(poseStage); }
    }
    public void PoseStageClosed(StaffPoseStage closed)
    {
        if (poseStage != closed) return;
        poseStage = null; Tools.hidden = previousToolsHidden;
        if (previousSelection != null) Selection.objects = previousSelection.Where(o => o != null).ToArray();
        previousSelection = null; Dispose(); Repaint();
    }
    private void FramePose()
    {
        if (!IsEditingPose) return;
        var view = SceneView.lastActiveSceneView ?? GetWindow<SceneView>();
        view.Frame(new Bounds(new Vector3(0, 1, 0), new Vector3(2.3f, 2.3f, 2.3f)), false);
        view.Focus();
    }
    private void SelectPoseBone(HumanBodyBones bone)
    {
        selectedPoseBone = bone;
        if (!IsEditingPose) return;
        var transform = SelectedPoseTransform;
        if (transform != null) Selection.activeTransform = transform;
        SceneView.RepaintAll(); Repaint();
    }
    private bool DrawPoseEditor()
    {
        GUILayout.Label("Experimental pose authoring", EditorStyles.boldLabel);
        int next = EditorGUILayout.Popup("Pose phase", selectedPosePhase, StaffCombatStancePrototype.Phases);
        if (next != selectedPosePhase)
        {
            selectedPosePhase = next;
            if (IsEditingPose) { poseStage.session.SwitchPhase(next); SelectPoseBone(selectedPoseBone); }
        }
        if (!IsEditingPose)
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Edit Pose in Scene View")) BeginPoseMode();
            return IsEditingPose;
        }
        var session = poseStage.session;
        session.EnforceLocks(); session.CaptureDraft();
        EditorGUILayout.HelpBox("Isolated Stage. Animator is disabled. Staff supports Move and Rotate with local handles; scale stays locked. Position and rotation are saved per phase. Check hand contact after adjustments.", MessageType.Info);
        EditorGUILayout.LabelField("Pose key", new[] { "Enter: 65% intermediate, ends at Hold", "Hold: sustained pose", "Shot: 50% impulse, returns to Hold", "Exit: 50% recovery, ends at Idle" }[selectedPosePhase]);
        int equipment = EditorGUILayout.Popup("Preview staff", staffIndex, new[] { "Initial", "Arcane", "Fire", "Frost" });
        if (equipment != staffIndex) { session.Flush(); staffIndex = equipment; session.Equip(equipment); SelectPoseBone(selectedPoseBone); }
        if (GUILayout.Toggle(selectedStaff, "Staff / Cajado", "Button"))
        { selectedStaff = true; SelectPoseBone(selectedPoseBone); }
        foreach (var bone in StaffPoseAuthoring.Bones)
        {
            bool available = session.Animator.GetBoneTransform(bone) != null;
            using (new EditorGUI.DisabledScope(!available))
                if (GUILayout.Toggle(!selectedStaff && selectedPoseBone == bone, bone + (available ? "" : " — not mapped"), "Button"))
                { selectedStaff = false; SelectPoseBone(bone); }
        }
        var selected = SelectedPoseTransform;
        if (selected != null)
        {
            if (selectedStaff)
            {
                moveStaff = GUILayout.Toolbar(moveStaff ? 0 : 1, new[] { "Move / Mover", "Rotate / Girar" }) == 0;
                EditorGUI.BeginChangeCheck();
                Vector3 position = EditorGUILayout.Vector3Field("Local position", selected.localPosition);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(selected, "Move experimental staff"); selected.localPosition = position;
                    session.CaptureDraft(); session.Flush(); SceneView.RepaintAll();
                }
            }
            EditorGUI.BeginChangeCheck();
            Vector3 rotation = EditorGUILayout.Vector3Field("Local rotation (degrees)", selected.localEulerAngles);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(selected, "Rotate staff pose bone"); selected.localRotation = Quaternion.Euler(rotation);
                session.CaptureDraft(); session.Flush(); SceneView.RepaintAll();
            }
        }
        bool draft = poseLibrary.poses[selectedPosePhase].hasDraft;
        EditorGUILayout.LabelField("Pose status", draft ? "DRAFT — preserved, not approved for clips" : "Saved pose");
        copyPoseSource = EditorGUILayout.Popup("Copiar pose de…", copyPoseSource, StaffCombatStancePrototype.Phases);
        using (new EditorGUI.DisabledScope(copyPoseSource == selectedPosePhase))
            if (GUILayout.Button("Copiar pose salva para " + StaffCombatStancePrototype.Phases[selectedPosePhase]))
            {
                session.CopySavedPoseFrom(copyPoseSource);
                SceneView.RepaintAll();
                ShowNotification(new GUIContent("Pose copiada como rascunho. Ajuste e clique Save Pose."));
            }
        EditorGUILayout.HelpBox("Copia a pose aprovada da origem, incluindo o cajado. Substitui o rascunho desta fase; a pose salva só muda ao clicar Save Pose. A origem permanece intacta.", MessageType.None);
        if (GUILayout.Button("Save Pose")) session.Save();
        if (GUILayout.Button("Restore Original Pose (draft)")) session.RestoreOriginal();
        if (GUILayout.Button("Revert to Saved Pose")) session.RevertToSaved();
        if (GUILayout.Button("Update Clips from Saved Poses"))
        {
            StaffPoseAuthoring.Bake(poseLibrary); Dispose();
            ShowNotification(new GUIContent("Experimental clips updated; drafts were not baked."));
        }
        if (GUILayout.Button("Frame Character")) FramePose();
        if (GUILayout.Button("Exit Edit Pose / Play Full Sequence"))
        {
            LeavePoseMode(); time = 0; playing = true;
        }
        EditorGUILayout.HelpBox("Save Pose approves this phase. Update Clips bakes only saved poses into the existing experimental clips and keeps their GUIDs. Restore Original creates a draft; Save Pose makes that restoration persistent as an approved pose.", MessageType.None);
        return true;
    }
    private void PoseSceneGUI(SceneView view)
    {
        if (!IsEditingPose || StageUtility.GetCurrentStage() != poseStage) return;
        var session = poseStage.session; Tools.hidden = true; session.EnforceLocks();
        var selection = Selection.activeTransform;
        foreach (var bone in StaffPoseAuthoring.Bones)
        {
            var t = session.Animator.GetBoneTransform(bone); if (t == null) continue;
            if (selection == t) { selectedPoseBone = bone; selectedStaff = false; }
            Handles.color = bone == selectedPoseBone ? Color.yellow : new Color(.25f, .9f, 1);
            float size = HandleUtility.GetHandleSize(t.position) * .045f;
            if (Handles.Button(t.position, Quaternion.identity, size, size * 1.4f, Handles.SphereHandleCap))
            { selectedStaff = false; SelectPoseBone(bone); }
            if (t.parent != null) Handles.DrawLine(t.parent.position, t.position);
        }
        if (Selection.activeTransform == session.Staff) selectedStaff = true;
        var selected = SelectedPoseTransform;
        if (selected != null)
        {
            if (selectedStaff && Event.current.type == EventType.KeyDown && !Event.current.alt &&
                (Event.current.keyCode == KeyCode.W || Event.current.keyCode == KeyCode.E))
            {
                moveStaff = Event.current.keyCode == KeyCode.W;
                Event.current.Use(); Repaint();
            }
            Handles.Label(selected.position + Vector3.up * .06f, (selectedStaff ? "Staff" : selectedPoseBone.ToString()) +
                (selectedStaff && moveStaff ? " — local position" : " — local rotation"));
            EditorGUI.BeginChangeCheck();
            Quaternion rotation = selected.rotation;
            Vector3 position = selected.position;
            if (selectedStaff && moveStaff) position = Handles.PositionHandle(position, rotation);
            else rotation = Handles.RotationHandle(rotation, position);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(selected, selectedStaff && moveStaff ? "Move experimental staff" : "Rotate staff pose bone");
                selected.rotation = rotation;
                if (selectedStaff && moveStaff) selected.position = position;
                session.CaptureDraft(); Repaint();
            }
        }
        session.CaptureDraft();
        if (Event.current.rawType == EventType.MouseUp) session.Flush();
    }
}

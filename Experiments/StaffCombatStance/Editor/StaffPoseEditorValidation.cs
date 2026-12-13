using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StaffPoseEditorValidation
{
    [MenuItem("Tools/Player/Staff Combat Stance/Validate Pose Editor")]
    public static void Run()
    {
        int checks = 0;
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
        string folder = StaffPoseAuthoring.Folder + "/Validation";
        StaffPoseAuthoring.EnsureFolder(folder);
        var library = UnityEngine.Object.Instantiate(StaffPoseAuthoring.LoadOrCreate());
        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/PosePersistence.asset");
        AssetDatabase.CreateAsset(library, path);
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            Quaternion edited;
            using (var session = new StaffPoseSession(scene, library, 1, 0))
            {
                Check(!session.Animator.enabled, "Animator must be disabled");
                Check(session.Animator.GetBoneTransform(HumanBodyBones.Spine) != null, "Spine mapping");
                var arm = session.Animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                arm.localRotation *= Quaternion.Euler(3, 5, -2); edited = arm.localRotation;
                session.CaptureDraft(); session.Flush();
                Check(library.poses[1].hasDraft, "Draft capture");
                session.SwitchPhase(2); session.SwitchPhase(1);
                Check(Quaternion.Angle(arm.localRotation, edited) < .01f, "Draft phase roundtrip");
                session.Save();
                Check(!library.poses[1].hasDraft, "Approval clears draft");
                var hand = session.Animator.GetBoneTransform(HumanBodyBones.RightHand);
                for (int staff = 0; staff < 4; staff++)
                {
                    session.Equip(staff);
                    var children = hand.GetComponentsInChildren<Transform>(true);
                    var before = children.Select(t => t.localPosition).ToArray();
                    var rotations = children.Select(t => t.localRotation).ToArray();
                    arm.localRotation *= Quaternion.Euler(0, 2, 0); session.EnforceLocks();
                    Check(children.Select((t, i) => Vector3.Distance(t.localPosition, before[i]) < .00001f &&
                        Quaternion.Angle(t.localRotation, rotations[i]) < .01f).All(v => v), "Staff grip " + staff);
                }
                session.RevertToSaved();
                Check(Quaternion.Angle(arm.localRotation, edited) < .01f, "Revert approved pose");
                session.RestoreOriginal();
                Check(library.poses[1].hasDraft && library.poses[1].original.All(v =>
                    Quaternion.Angle(session.Animator.GetBoneTransform(v.bone).localRotation, v.localRotation) < .01f), "Restore originals");
                session.RevertToSaved();
                Quaternion offset = Quaternion.Euler(12, -18, 7);
                session.Staff.localRotation *= offset;
                session.Staff.localPosition += new Vector3(.03f, -.02f, .04f);
                session.CaptureDraft(); session.Flush();
                Quaternion staffEdited = session.StaffOffset;
                Vector3 staffPosition = session.StaffPositionOffset;
                session.SwitchPhase(0); session.SwitchPhase(1);
                Check(Vector3.Distance(session.StaffPositionOffset, staffPosition) < .00001f, "Staff position draft phase switch");
                Check(Quaternion.Angle(session.StaffOffset, staffEdited) < .02f, "Staff draft survives phase switch");
                session.Save();
                Check(Quaternion.Angle(library.poses[1].staffApproved, staffEdited) < .02f, "Staff approved rotation");
                Check(Vector3.Distance(library.poses[1].staffPositionApproved, staffPosition) < .00001f, "Staff approved position");
                for (int staff = 0; staff < 4; staff++)
                {
                    session.Equip(staff);
                    Check(Quaternion.Angle(session.StaffOffset, staffEdited) < .02f, "Relative rotation on staff " + staff);
                    Check(Vector3.Distance(session.StaffPositionOffset, staffPosition) < .00001f, "Relative position on staff " + staff);
                }
                session.RestoreOriginal();
                Check(Quaternion.Angle(session.StaffOffset, Quaternion.identity) < .02f, "Staff original rotation restored");
                Check(session.StaffPositionOffset.sqrMagnitude < .00000001f, "Staff original position restored");
                session.RevertToSaved();
                Check(Quaternion.Angle(session.StaffOffset, staffEdited) < .02f, "Staff revert approved rotation");
                Check(Vector3.Distance(session.StaffPositionOffset, staffPosition) < .00001f, "Staff position revert");
                session.Equip(0);
                Vector3 initialPosition = session.Staff.localPosition;
                Quaternion initialRotation = session.Staff.localRotation;
                session.Equip(0);
                Check(Vector3.Distance(session.Staff.localPosition, initialPosition) < .00001f &&
                    Quaternion.Angle(session.Staff.localRotation, initialRotation) < .02f, "Re-equipping initial staff does not accumulate offsets");
            }
            Check(File.ReadAllText(path).Contains("approved:"), "Serialized asset on disk");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            library = AssetDatabase.LoadAssetAtPath<StaffPoseLibrary>(path);
            using (var reopened = new StaffPoseSession(scene, library, 1, 0))
            {
                Check(Quaternion.Angle(reopened.Animator.GetBoneTransform(HumanBodyBones.RightUpperArm).localRotation, edited) < .01f, "Saved asset reopen");
                Check(Quaternion.Angle(reopened.StaffOffset, library.poses[1].staffApproved) < .02f, "Staff saved asset reopen");
                Check(Vector3.Distance(reopened.StaffPositionOffset, library.poses[1].staffPositionApproved) < .00001f, "Staff position asset reopen");
            }
            string clips = folder + "/Clips";
            StaffPoseAuthoring.BakeTo(library, clips);
            var paths = StaffCombatStancePrototype.Phases.Select(p => clips + "/Staff" + p + ".anim").ToArray();
            var guids = paths.Select(AssetDatabase.AssetPathToGUID).ToArray();
            var staffPaths = Enumerable.Range(0, 4).Select(i => StaffPoseAuthoring.StaffRotationPath(clips, i)).ToArray();
            var staffGuids = staffPaths.Select(AssetDatabase.AssetPathToGUID).ToArray();
            StaffPoseAuthoring.BakeTo(library, clips);
            Check(paths.Select(AssetDatabase.AssetPathToGUID).SequenceEqual(guids), "Stable clip GUIDs");
            Check(staffPaths.Select(AssetDatabase.AssetPathToGUID).SequenceEqual(staffGuids), "Stable staff clip GUIDs");
            var sample = new GameObject("Staff rotation validation");
            try
            {
                var staffHold = AssetDatabase.LoadAssetAtPath<AnimationClip>(staffPaths[1]);
                staffHold.SampleAnimation(sample, .4f);
                Check(Quaternion.Angle(sample.transform.localRotation, library.poses[1].staffApproved) < .02f, "Baked staff rotation playback");
                Check(Vector3.Distance(sample.transform.localPosition, library.poses[1].staffPositionApproved) < .00001f, "Baked staff position playback");
                var staffEnter = AssetDatabase.LoadAssetAtPath<AnimationClip>(staffPaths[0]);
                staffEnter.SampleAnimation(sample, staffEnter.length);
                Check(Quaternion.Angle(sample.transform.localRotation, library.poses[1].staffApproved) < .02f, "Staff Enter/Hold continuity");
                Check(Vector3.Distance(sample.transform.localPosition, library.poses[1].staffPositionApproved) < .00001f, "Staff position Enter/Hold continuity");
                AssetDatabase.LoadAssetAtPath<AnimationClip>(staffPaths[3]).SampleAnimation(sample, StaffCombatStancePrototype.Durations[3]);
                Check(Quaternion.Angle(sample.transform.localRotation, Quaternion.identity) < .02f, "Staff returns to original Idle attachment");
                Check(sample.transform.localPosition.sqrMagnitude < .00000001f, "Staff position returns to Idle attachment");
            }
            finally { UnityEngine.Object.DestroyImmediate(sample); }
            foreach (string clipPath in paths)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                Check(AnimationUtility.GetCurveBindings(clip).All(b => b.type == typeof(Animator) && b.path == "" && StaffPoseAuthoring.AllowedBinding(b.propertyName)), "Upper body curves only");
                Check(AnimationUtility.GetAnimationEvents(clip).Length == 0, "No gameplay events");
            }
            var enterClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(paths[0]);
            var holdClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(paths[1]);
            foreach (var binding in AnimationUtility.GetCurveBindings(holdClip))
                Check(Mathf.Abs(AnimationUtility.GetEditorCurve(holdClip, binding).Evaluate(0) -
                    AnimationUtility.GetEditorCurve(enterClip, binding).Evaluate(enterClip.length)) < .0001f, "Enter/Hold continuity");
            string sourceBefore = JsonUtility.ToJson(library.poses[1]);
            var destinationApproved = StaffPoseAuthoring.Copy(library.poses[2].approved);
            using (var copySession = new StaffPoseSession(scene, library, 2, 0))
            {
                copySession.CopySavedPoseFrom(1);
                Check(library.poses[2].hasDraft, "Copy creates destination draft");
                Check(JsonUtility.ToJson(library.poses[1]) == sourceBefore, "Copy preserves source");
                Check(destinationApproved.All(v => library.poses[2].approved.Any(p => p.bone == v.bone &&
                    Quaternion.Angle(p.localRotation, v.localRotation) < .02f)), "Copy preserves approved destination");
                Check(library.poses[1].approved.All(v => Quaternion.Angle(copySession.Animator.GetBoneTransform(v.bone).localRotation, v.localRotation) < .02f), "Copied bone rotations");
                Check(Vector3.Distance(copySession.StaffPositionOffset, library.poses[1].staffPositionApproved) < .00001f &&
                    Quaternion.Angle(copySession.StaffOffset, library.poses[1].staffApproved) < .02f, "Copied staff transform");
                Check(!ReferenceEquals(library.poses[2].draft[0], library.poses[1].approved[0]), "Copied bones are independent");
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            library = AssetDatabase.LoadAssetAtPath<StaffPoseLibrary>(path);
            using (var copyReopened = new StaffPoseSession(scene, library, 2, 0))
            {
                Check(library.poses[2].hasDraft && library.poses[1].approved.All(v =>
                    Quaternion.Angle(copyReopened.Animator.GetBoneTransform(v.bone).localRotation, v.localRotation) < .02f), "Copied draft persists across reopen");
                copyReopened.RevertToSaved();
                Check(!library.poses[2].hasDraft, "Copied draft can be reverted");
            }
            Check(!EditorUtility.scriptCompilationFailed, "Script compilation");
            StaffPoseAuthoring.EnsureFolder(StaffPoseAuthoring.Folder + "/Reports");
            File.WriteAllText(StaffPoseAuthoring.Folder + "/Reports/PoseEditorValidation.txt",
                checks + " checks passed. Editor-only validation; no Play Mode or manual gizmo interaction claimed.\nTest asset: " + path);
            Debug.Log("Staff Pose Editor: " + checks + " checks passed.");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Editor-only experiment. No references from a production prefab/controller.
public static class StaffCombatStancePrototype
{
    public const string Folder = "Assets/Experiments/StaffCombatStance";
    public static readonly string[] Phases = { "Enter", "Hold", "Shot", "Exit" };
    public static readonly float[] Durations = { .32f, 1.2f, .24f, .28f };
    public static AnimationClip Source(string name) => AssetDatabase.LoadAllAssetsAtPath(
        "Assets/Characters/Mixamo/" + name + ".fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));

    public static bool Included(string name) => name.StartsWith("Right Shoulder ") ||
        name.StartsWith("Right Arm ") || name.StartsWith("Right Forearm ") ||
        name.StartsWith("Right Hand ") || name.StartsWith("Right Thumb ") ||
        name.StartsWith("Right Little ") || name == "Spine Front-Back";

    private static string Binding(string muscle)
    {
        foreach (string finger in new[] { "Thumb", "Little" })
        {
            string prefix = "Right " + finger + " ";
            if (muscle.StartsWith(prefix)) return "RightHand." + finger + "." + muscle.Substring(prefix.Length);
        }
        return muscle;
    }

    [MenuItem("Tools/Player/Staff Combat Stance/Generate Isolated Prototype")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
        if (AssetDatabase.LoadAssetAtPath<StaffPoseLibrary>(StaffPoseAuthoring.LibraryPath) != null)
            throw new InvalidOperationException("A pose library already exists. Use the pose editor to restore poses or update clips without overwriting manual work.");
        var actor = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MixamoPlayerSetup.VisualPath));
        actor.hideFlags = HideFlags.HideAndDontSave;
        var animator = actor.GetComponentInChildren<Animator>();
        animator.runtimeAnimatorController = null; animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        // HumanPoseHandler bodyPosition is normalized by human scale. Author
        // in model space, not under the prefab's visual offset/scale, otherwise
        // SetHumanPose offsets the hips before the arm solve.
        animator.transform.localPosition = Vector3.zero;
        animator.transform.localRotation = Quaternion.identity;
        animator.transform.localScale = Vector3.one;
        var graph = PlayableGraph.Create("Staff stance reference");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var reference = AnimationClipPlayable.Create(graph, Source("Idle 01"));
        AnimationPlayableOutput.Create(graph, "Reference", animator).SetSourcePlayable(reference);
        graph.Play(); graph.Evaluate(0);
        using var handler = new HumanPoseHandler(animator.avatar, animator.transform);
        var idle = new HumanPose(); handler.GetHumanPose(ref idle);
        float[] original = (float[])idle.muscles.Clone();
        var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        var staff = actor.GetComponentInChildren<PlayerStaffVisual>().transform;
        Quaternion grip = Quaternion.FromToRotation(staff.up, animator.transform.forward) * hand.rotation;
        var report = new List<string> { "Authored from evaluated Idle, not copied Ice curves.",
            "Right hand holds the original staff offset. Two-bone solve is offline only.",
            "Target hand in model coordinates: (0.28, 1.22, 0.30)." };
        try
        {
            for (int phase = 0; phase < Phases.Length; phase++)
            {
                float duration = Durations[phase];
                int count = Mathf.CeilToInt(duration * 60) + 1;
                var curves = HumanTrait.MuscleName.Select(_ => new List<Keyframe>()).ToArray();
                for (int frame = 0; frame < count; frame++)
                {
                    float t = (float)frame / (count - 1);
                    idle.muscles = (float[])original.Clone(); handler.SetHumanPose(ref idle);
                    float impulse = phase == 2 ? Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * Mathf.PI) : 0;
                    Vector3 target = animator.transform.TransformPoint(new Vector3(.28f, 1.22f, .30f + .025f * impulse));
                    SolveArm(animator, target, grip);
                    var pose = new HumanPose(); handler.GetHumanPose(ref pose);
                    float blend = phase == 0 ? Mathf.SmoothStep(0, 1, t) : phase == 3 ? Mathf.SmoothStep(1, 0, t) : 1;
                    for (int muscle = 0; muscle < curves.Length; muscle++)
                    {
                        if (!Included(HumanTrait.MuscleName[muscle])) continue;
                        float value = Mathf.Lerp(original[muscle], pose.muscles[muscle], blend);
                        if (HumanTrait.MuscleName[muscle] == "Spine Front-Back")
                            value = original[muscle] + .025f * impulse;
                        curves[muscle].Add(new Keyframe(t * duration, value));
                    }
                }
                string path = Folder + "/Staff" + Phases[phase] + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
                clip.ClearCurves(); clip.name = "Staff" + Phases[phase]; clip.frameRate = 60;
                for (int muscle = 0; muscle < curves.Length; muscle++)
                    if (curves[muscle].Count > 0) clip.SetCurve("", typeof(Animator), Binding(HumanTrait.MuscleName[muscle]), new AnimationCurve(curves[muscle].ToArray()));
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = phase == 1; settings.loopBlend = false;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
                EditorUtility.SetDirty(clip);
                report.Add(clip.name + ": " + clip.length.ToString("F3") + "s; humanoid=" + clip.humanMotion);
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Folder + "/Reports");
            File.WriteAllLines(Folder + "/Reports/Generation.txt", report);
        }
        finally { graph.Destroy(); UnityEngine.Object.DestroyImmediate(actor); }
    }

    // Geometric authoring helper; no solver component is added to the character.
    private static void SolveArm(Animator a, Vector3 target, Quaternion grip)
    {
        var upper = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var lower = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
        var hand = a.GetBoneTransform(HumanBodyBones.RightHand);
        float first = Vector3.Distance(upper.position, lower.position), second = Vector3.Distance(lower.position, hand.position);
        Vector3 direction = target - upper.position;
        float distance = Mathf.Clamp(direction.magnitude, Mathf.Abs(first - second) + .001f, (first + second) * .94f);
        direction.Normalize(); target = upper.position + direction * distance;
        Vector3 pole = a.transform.TransformPoint(new Vector3(.65f, 1.20f, -.05f)) - upper.position;
        Vector3 side = Vector3.ProjectOnPlane(pole, direction).normalized;
        float along = (first * first - second * second + distance * distance) / (2 * distance);
        Vector3 elbow = upper.position + direction * along + side * Mathf.Sqrt(Mathf.Max(0, first * first - along * along));
        upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, target - lower.position) * lower.rotation;
        hand.rotation = grip;
    }
}

public sealed partial class StaffCombatStancePreview : EditorWindow
{
    private PreviewRenderUtility preview;
    private GameObject actor;
    private Animator animator;
    private PlayableGraph graph;
    private AnimationLayerMixerPlayable mixer;
    private AnimationClipPlayable baseClip, actionClip;
    private AvatarMask mask;
    private Transform staff, muzzle;
    private Quaternion previewStaffBaseRotation;
    private Vector3 previewStaffBasePosition;
    private AnimationClip[] previewStaffRotations;
    private Material markerMaterial;
    private double last;
    private float time;
    private int phase = -2, staffIndex;
    private bool walking, playing = true;
    private float yaw = 25;
    private string[] staffPaths;
    private static bool PreviewSuspended => EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling;
    public bool HasPreviewGraph => graph.IsValid();

    [MenuItem("Tools/Player/Staff Combat Stance/Open Isolated Preview")]
    public static void Open() => GetWindow<StaffCombatStancePreview>("Staff Combat Stance");

    private void OnEnable() { EditorApplication.update += Tick; last = EditorApplication.timeSinceStartup; EnablePoseEditor(); }
    private void OnDisable() { DisablePoseEditor(); EditorApplication.update -= Tick; Dispose(); }
    private void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (playing && !IsEditingPose && !PreviewSuspended) time += Mathf.Min(.05f, (float)(now - last));
        last = now; Repaint();
    }
    private void Dispose()
    {
        if (graph.IsValid()) graph.Destroy();
        graph = default; mixer = default; baseClip = default; actionClip = default;
        phase = -2;
        if (mask != null) DestroyImmediate(mask);
        if (markerMaterial != null) DestroyImmediate(markerMaterial);
        mask = null; markerMaterial = null;
        preview?.Cleanup(); preview = null; actor = null; animator = null;
        staff = null; muzzle = null; previewStaffRotations = null;
    }
    private void Initialize()
    {
        if (PreviewSuspended) throw new InvalidOperationException("The experimental preview is available only in Edit Mode after compilation.");
        Dispose();
        preview = new PreviewRenderUtility();
        actor = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MixamoPlayerSetup.VisualPath));
        preview.AddSingleGO(actor);
        animator = actor.GetComponentInChildren<Animator>();
        animator.runtimeAnimatorController = null; animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var originalStaff = actor.GetComponentInChildren<PlayerStaffVisual>(true).gameObject;
        staff = originalStaff.transform;
        staffPaths = AssetDatabase.FindAssets("t:EpicStaffData").Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
        if (staffIndex > 0 && staffIndex <= staffPaths.Length)
        {
            var data = AssetDatabase.LoadAssetAtPath<EpicStaffData>(staffPaths[staffIndex - 1]);
            originalStaff.SetActive(false);
            staff = Instantiate(data.visual, animator.GetBoneTransform(data.hand), false).transform;
            staff.localPosition = data.localPosition; staff.localRotation = Quaternion.Euler(data.localEulerAngles); staff.localScale = data.localScale;
        }
        previewStaffBaseRotation = staff.localRotation;
        previewStaffBasePosition = staff.localPosition;
        previewStaffRotations = Enumerable.Range(0, 4).Select(i => AssetDatabase.LoadAssetAtPath<AnimationClip>(
            StaffPoseAuthoring.StaffRotationPath(StaffCombatStancePrototype.Folder, i))).ToArray();
        // Experimental socket exists on the disposable preview only.
        muzzle = new GameObject("Staff Muzzle (preview only)").transform;
        muzzle.SetParent(staff, false);
        // Socket +Z follows the authored shaft +Y. Future aim can orient an
        // independent aim frame without changing the current caster.
        muzzle.localRotation = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
        var existing = staff.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "SpellOrigin");
        if (existing != null) muzzle.position = existing.position;
        else
        {
            float extent = 0;
            foreach (var r in staff.GetComponentsInChildren<Renderer>())
                foreach (float x in new[] { -1f, 1f }) foreach (float y in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
                    extent = Mathf.Max(extent, staff.InverseTransformPoint(r.bounds.center + Vector3.Scale(r.bounds.extents, new Vector3(x, y, z))).y);
            muzzle.localPosition = Vector3.up * extent;
        }
        var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        marker.name = "Experimental muzzle marker"; marker.transform.SetParent(muzzle, false);
        marker.transform.localScale = Vector3.one * (.025f / Mathf.Max(.001f, muzzle.lossyScale.x));
        DestroyImmediate(marker.GetComponent<Collider>());
        markerMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        markerMaterial.SetColor("_BaseColor", new Color(.15f, 1, .4f));
        marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
        graph = PlayableGraph.Create("Isolated Staff Stance"); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        mixer = AnimationLayerMixerPlayable.Create(graph, 2);
        baseClip = AnimationClipPlayable.Create(graph, StaffCombatStancePrototype.Source(walking ? "Walking" : "Idle 01"));
        baseClip.SetApplyFootIK(false); graph.Connect(baseClip, 0, mixer, 0); mixer.SetInputWeight(0, 1);
        mask = new AvatarMask();
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i,
            i == (int)AvatarMaskBodyPart.RightArm || i == (int)AvatarMaskBodyPart.RightFingers ||
            i == (int)AvatarMaskBodyPart.LeftArm || i == (int)AvatarMaskBodyPart.LeftFingers || i == (int)AvatarMaskBodyPart.Body);
        mixer.SetLayerMaskFromAvatarMask(1, mask);
        AnimationPlayableOutput.Create(graph, "Preview", animator).SetSourcePlayable(mixer);
        graph.Play(); phase = -2;
        preview.camera.nearClipPlane = .01f; preview.camera.farClipPlane = 30; preview.camera.fieldOfView = 32;
        preview.camera.clearFlags = CameraClearFlags.Color; preview.camera.backgroundColor = new Color(.07f, .08f, .11f);
        preview.lights[0].intensity = 1.4f; preview.lights[0].transform.rotation = Quaternion.Euler(40, -30, 0);
        preview.lights[1].intensity = .8f;
    }

    // Idle -> Enter -> Hold -> Shot -> Hold -> Shot -> Exit -> Idle.
    private static void EvaluatePhase(float time, out int p, out float local)
    {
        float[] spans = { 1f, .32f, 1.4f, .24f, .6f, .24f, .28f, .8f };
        int[] phases = { -1, 0, 1, 2, 1, 2, 3, -1 };
        local = Mathf.Repeat(time, spans.Sum()); p = -1;
        for (int i = 0; i < spans.Length; i++) { if (local < spans[i]) { p = phases[i]; return; } local -= spans[i]; }
    }
    public void Sample(float at)
    {
        if (PreviewSuspended) { Dispose(); return; }
        // Unity can invalidate a preview graph independently of the render
        // utility when entering Play Mode or reloading the scene/domain.
        if (preview == null || actor == null || animator == null || !graph.IsValid() || !baseClip.IsValid() || !mixer.IsValid()) Initialize();
        EvaluatePhase(at, out int next, out float local);
        if (phase != next || next >= 0 && !actionClip.IsValid())
        {
            if (actionClip.IsValid()) { graph.Disconnect(mixer, 1); graph.DestroyPlayable(actionClip); }
            actionClip = default;
            if (next >= 0)
            {
                actionClip = AnimationClipPlayable.Create(graph, AssetDatabase.LoadAssetAtPath<AnimationClip>(
                    StaffCombatStancePrototype.Folder + "/Staff" + StaffCombatStancePrototype.Phases[next] + ".anim"));
                actionClip.SetApplyFootIK(false); graph.Connect(actionClip, 0, mixer, 1);
            }
            phase = next;
        }
        baseClip.SetTime(at); if (next >= 0) actionClip.SetTime(local);
        mixer.SetInputWeight(1, next >= 0 ? 1 : 0); graph.Evaluate(0);
        if (next >= 0 && previewStaffRotations[next] != null)
        {
            // Older auxiliary clips contain rotation only.
            staff.localPosition = Vector3.zero;
            previewStaffRotations[next].SampleAnimation(staff.gameObject, local);
            staff.localRotation = previewStaffBaseRotation * StaffPoseAuthoring.ValidRotation(staff.localRotation);
            staff.localPosition = previewStaffBasePosition + staff.localPosition;
        }
        else { staff.localRotation = previewStaffBaseRotation; staff.localPosition = previewStaffBasePosition; }
    }
    private void OnGUI()
    {
        if (GUILayout.Button("Editar pose da corrida")) MageRunPoseWindow.Open();
        if (PreviewSuspended)
        {
            EditorGUILayout.HelpBox("Staff Combat Stance preview is paused during Play Mode and script compilation. Saved poses remain intact. Return to Edit Mode to preview or edit.", MessageType.Info);
            return;
        }
        bool editing = IsEditingPose;
        if (editing) poseScroll = EditorGUILayout.BeginScrollView(poseScroll);
        bool poseDrawn;
        try { poseDrawn = DrawPoseEditor(); }
        finally { if (editing) EditorGUILayout.EndScrollView(); }
        if (poseDrawn) return;
        if (AssetDatabase.LoadAssetAtPath<AnimationClip>(StaffCombatStancePrototype.Folder + "/StaffEnter.anim") == null)
        {
            if (GUILayout.Button("Generate isolated prototype")) StaffCombatStancePrototype.Build();
            return;
        }
        EditorGUI.BeginChangeCheck();
        walking = EditorGUILayout.Toggle("Walking base animation", walking);
        staffIndex = EditorGUILayout.Popup("Staff", staffIndex, new[] { "Initial", "Arcane", "Fire", "Frost" });
        if (EditorGUI.EndChangeCheck()) Initialize();
        playing = EditorGUILayout.Toggle("Play sequence", playing);
        yaw = EditorGUILayout.Slider("View angle", yaw, -180, 180);
        time = EditorGUILayout.Slider("Timeline", Mathf.Repeat(time, 4.88f), 0, 4.879f);
        EditorGUILayout.HelpBox("Editor-only. Idle / Enter / Hold / Shot / Hold / Shot / Exit. Green marker: experimental muzzle. No projectile or gameplay changes.", MessageType.Info);
        var rect = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        Sample(time);
        if (Event.current.type != EventType.Repaint) return;
        DrawCamera();
        preview.BeginPreview(rect, GUIStyle.none); preview.camera.Render();
        GUI.DrawTexture(rect, preview.EndPreview(), ScaleMode.StretchToFill, false);
    }
    private void DrawCamera()
    {
        preview.camera.transform.position = Quaternion.Euler(0, yaw, 0) * new Vector3(0, .8f, 4);
        preview.camera.transform.LookAt(new Vector3(0, 0, .05f));
    }

    public Texture2D Capture(float at, bool walk, int equipment, float angle)
    {
        walking = walk; staffIndex = equipment; yaw = angle; Initialize(); Sample(at); DrawCamera();
        preview.BeginStaticPreview(new Rect(0, 0, 500, 500)); preview.camera.Render(); return preview.EndStaticPreview();
    }

    public string Metrics() => "staff angle to forward=" + Vector3.Angle(staff.up, animator.transform.forward).ToString("F2") +
        "; hand=" + animator.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightHand).position).ToString("F3") +
        "; grip parent=" + staff.parent.name + "; local=" + staff.localPosition.ToString("F8") +
        "; wrist=" + animator.GetBoneTransform(HumanBodyBones.RightHand).localEulerAngles.ToString("F2");

    public Vector3 HandPosition => animator.transform.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightHand).position);
    public Quaternion HandRotation => animator.GetBoneTransform(HumanBodyBones.RightHand).rotation;
    public float AimError => Vector3.Angle(staff.up, animator.transform.forward);
    public float Extension
    {
        get
        {
            var u = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var e = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var h = animator.GetBoneTransform(HumanBodyBones.RightHand);
            return Vector3.Distance(u.position, h.position) / (Vector3.Distance(u.position, e.position) + Vector3.Distance(e.position, h.position));
        }
    }
}

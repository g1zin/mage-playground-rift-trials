using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class MageRunPoseWindow : EditorWindow
{
    [SerializeField] private MageSchool school;
    [SerializeField] private int boneIndex = 6;
    [SerializeField] private bool selectStaff, moveStaff;
    [SerializeField] private float cycle;
    private bool playing, previousToolsHidden;
    private double last;
    private Vector2 scroll;
    private UnityEngine.Object[] previousSelection;
    private MageRunPoseStage stage;
    private MageRunPoseProfile profile;
    private MageRunPoseDraft draft;
    private static readonly string[] BoneLabels = { "Tronco", "Pescoço", "Cabeça", "Ombro esquerdo", "Ombro direito",
        "Braço esquerdo", "Braço direito", "Antebraço esquerdo", "Antebraço direito", "Mão esquerda", "Mão direita" };
    public bool IsEditing => stage != null && stage.session != null;
    private Transform Selected => !IsEditing ? null : selectStaff ? stage.session.Staff :
        stage.session.Animator.GetBoneTransform(MageRunPoseAuthoring.Bones[boneIndex]);

    [MenuItem("Tools/Player/Staff Combat Stance/Edit Run Pose")]
    public static void Open()
    {
        var window = GetWindow<MageRunPoseWindow>("Pose da corrida");
        window.minSize = new Vector2(360, 440); window.Show();
        if (!EditorApplication.isPlayingOrWillChangePlaymode) window.OpenPreview();
    }
    private void OnEnable()
    {
        EditorApplication.update += Tick; SceneView.duringSceneGui += SceneGUI;
        Undo.undoRedoPerformed += UndoChanged;
        AssemblyReloadEvents.beforeAssemblyReload += ClosePreview;
        EditorApplication.playModeStateChanged += PlayChanged; last = EditorApplication.timeSinceStartup;
    }
    private void OnDisable()
    {
        ClosePreview(); EditorApplication.update -= Tick; SceneView.duringSceneGui -= SceneGUI;
        Undo.undoRedoPerformed -= UndoChanged;
        AssemblyReloadEvents.beforeAssemblyReload -= ClosePreview;
        EditorApplication.playModeStateChanged -= PlayChanged;
    }
    private void PlayChanged(PlayModeStateChange state) => ClosePreview();
    private void UndoChanged() { Resample(); Repaint(); }
    private void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (IsEditing && playing && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
        {
            float dt = Mathf.Min(.05f, (float)(now - last));
            cycle = Mathf.Repeat(cycle + dt / profile.runClip.length * 1.17f, 1);
            stage.session.Sample(profile.runClip, cycle, draft.pose, dt);
            SceneView.RepaintAll(); Repaint();
        }
        last = now;
    }
    public void OpenPreview()
    {
        if (IsEditing || EditorApplication.isPlayingOrWillChangePlaymode) return;
        profile = MageRunPoseAuthoring.Profile(); draft = MageRunPoseAuthoring.Draft();
        previousToolsHidden = Tools.hidden; previousSelection = Selection.objects;
        stage = CreateInstance<MageRunPoseStage>(); stage.owner = this; stage.school = school;
        StageUtility.GoToStage(stage, true); Tools.hidden = true;
        Resample(); Select(); Frame();
    }
    public void ClosePreview()
    {
        playing = false;
        if (draft != null) AssetDatabase.SaveAssetIfDirty(draft);
        if (stage == null) return;
        if (StageUtility.GetCurrentStage() == stage) StageUtility.GoBackToPreviousStage();
        else { stage.session?.Dispose(); stage.session = null; Closed(stage); }
    }
    public void Closed(MageRunPoseStage value)
    {
        if (stage != value) return;
        stage = null; playing = false; Tools.hidden = previousToolsHidden;
        if (draft != null) AssetDatabase.SaveAssetIfDirty(draft);
        if (previousSelection != null) Selection.objects = Array.FindAll(previousSelection, item => item != null);
        previousSelection = null; Repaint();
    }
    private void Resample()
    {
        if (!IsEditing || profile == null || draft == null) return;
        stage.session.Sample(profile.runClip, cycle, draft.pose); SceneView.RepaintAll();
    }
    private void Select() { if (Selected != null) Selection.activeTransform = Selected; }
    private void Frame()
    {
        var view = SceneView.lastActiveSceneView ?? GetWindow<SceneView>();
        if (!IsEditing) return;
        var skins = stage.session.Actor.GetComponentsInChildren<SkinnedMeshRenderer>();
        var bounds = skins[0].bounds;
        foreach (var skin in skins) if (skin.enabled) bounds.Encapsulate(skin.bounds);
        view.LookAt(bounds.center, Quaternion.Euler(8, 155, 0), Mathf.Max(.8f, bounds.extents.magnitude), false, true);
    }
    private void Change(Action edit, string label)
    {
        Undo.RecordObject(draft, label); edit(); EditorUtility.SetDirty(draft); Resample(); Repaint();
    }
    private void OnGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        { EditorGUILayout.HelpBox("Saia do Play Mode para editar a corrida.", MessageType.Info); return; }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        try
        {
            EditorGUILayout.LabelField("Corrida — ajustes visuais", EditorStyles.boldLabel);
            if (profile != null) EditorGUILayout.ObjectField("Clip ativo", profile.runClip, typeof(AnimationClip), false);
            EditorGUILayout.HelpBox("A pose acompanha o ciclo inteiro da corrida frontal. Ajustes compartilhados pelas três escolas. Só o botão Aplicar altera a pose usada no jogo.", MessageType.Info);
            var nextSchool = (MageSchool)EditorGUILayout.EnumPopup("Escola da prévia", school);
            if (nextSchool != school) { ClosePreview(); school = nextSchool; OpenPreview(); }
            if (!IsEditing)
            { if (GUILayout.Button("Abrir prévia na Scene View")) OpenPreview(); return; }
            playing = EditorGUILayout.Toggle("Reproduzir ciclo", playing);
            EditorGUI.BeginChangeCheck();
            float time = EditorGUILayout.Slider("Ponto do ciclo", cycle, 0, 1);
            if (EditorGUI.EndChangeCheck()) { playing = false; cycle = time; Resample(); }
            int nextTarget = GUILayout.Toolbar(selectStaff ? 1 : 0, new[] { "Corpo / braços", "Cajado" });
            if ((nextTarget == 1) != selectStaff) { selectStaff = nextTarget == 1; Select(); }
            if (!selectStaff)
            {
                int nextBone = EditorGUILayout.Popup("Parte", boneIndex, BoneLabels);
                if (nextBone != boneIndex) { boneIndex = nextBone; Select(); }
            }
            using (new EditorGUI.DisabledScope(playing || Selected == null))
            {
                if (selectStaff)
                {
                    moveStaff = GUILayout.Toolbar(moveStaff ? 0 : 1, new[] { "Mover (W)", "Girar (E)" }) == 0;
                    EditorGUI.BeginChangeCheck();
                    var position = EditorGUILayout.Vector3Field("Deslocamento local", draft.pose.staffPosition);
                    if (EditorGUI.EndChangeCheck()) Change(() => draft.pose.staffPosition = position, "Mover cajado na corrida");
                }
                var rotation = selectStaff ? draft.pose.staffRotation : draft.pose.bones[boneIndex].rotation;
                EditorGUI.BeginChangeCheck();
                var angles = EditorGUILayout.Vector3Field("Ajuste angular local", Signed(rotation.eulerAngles));
                if (EditorGUI.EndChangeCheck()) Change(() => SetRotation(Quaternion.Euler(angles)), "Girar pose da corrida");
                if (GUILayout.Button("Zerar ajuste desta parte")) Change(() => {
                    SetRotation(Quaternion.identity); if (selectStaff) draft.pose.staffPosition = Vector3.zero;
                }, "Zerar parte da corrida");
            }
            EditorGUILayout.HelpBox("Pause o ciclo e use os controles na Scene View. Ossos permitem rotação; o cajado permite posição e rotação. Confira o contato da mão após mover o cajado.", MessageType.None);
            if (GUILayout.Button("Salvar rascunho")) { AssetDatabase.SaveAssetIfDirty(draft); ShowNotification(new GUIContent("Rascunho salvo")); }
            if (GUILayout.Button("Aplicar corrida no jogo"))
            {
                AssetDatabase.SaveAssetIfDirty(draft); MageRunPoseAuthoring.Publish(draft, profile);
                ShowNotification(new GUIContent("Pose da corrida aplicada"));
            }
            if (GUILayout.Button("Voltar à versão aplicada")) Change(() => draft.pose = profile.pose.Copy(), "Recuperar corrida aplicada");
            if (GUILayout.Button("Restaurar corrida original (rascunho)")) Change(() => draft.pose = MageRunPoseAuthoring.Neutral(), "Restaurar corrida original");
            if (GUILayout.Button("Enquadrar personagem")) Frame();
            if (GUILayout.Button("Fechar prévia")) ClosePreview();
        }
        finally { EditorGUILayout.EndScrollView(); }
    }
    private static Vector3 Signed(Vector3 v) => new Vector3(Mathf.DeltaAngle(0, v.x), Mathf.DeltaAngle(0, v.y), Mathf.DeltaAngle(0, v.z));
    private void SetRotation(Quaternion rotation)
    {
        if (selectStaff) draft.pose.staffRotation = rotation; else draft.pose.bones[boneIndex].rotation = rotation;
    }
    private void SceneGUI(SceneView view)
    {
        if (!IsEditing || StageUtility.GetCurrentStage() != stage) return;
        Tools.hidden = true;
        if (playing) return;
        for (int i = 0; i < MageRunPoseAuthoring.Bones.Length; i++)
        {
            var bone = stage.session.Animator.GetBoneTransform(MageRunPoseAuthoring.Bones[i]); if (bone == null) continue;
            if (Selection.activeTransform == bone && (selectStaff || boneIndex != i)) { boneIndex = i; selectStaff = false; Repaint(); }
            Handles.color = !selectStaff && boneIndex == i ? Color.yellow : Color.cyan;
            float size = HandleUtility.GetHandleSize(bone.position) * .035f;
            if (Handles.Button(bone.position, Quaternion.identity, size, size * 1.5f, Handles.SphereHandleCap))
            { boneIndex = i; selectStaff = false; Select(); Repaint(); }
        }
        if (Selection.activeTransform == stage.session.Staff) selectStaff = true;
        var selected = Selected; if (selected == null) return;
        if (selectStaff && Event.current.type == EventType.KeyDown && !Event.current.alt &&
            (Event.current.keyCode == KeyCode.W || Event.current.keyCode == KeyCode.E))
        { moveStaff = Event.current.keyCode == KeyCode.W; Event.current.Use(); Repaint(); }
        Handles.Label(selected.position + Vector3.up * .08f, selectStaff ? "Cajado — corrida" : BoneLabels[boneIndex]);
        EditorGUI.BeginChangeCheck();
        var before = selected.localRotation;
        var position = selected.position; var rotation = selected.rotation;
        if (selectStaff && moveStaff) position = Handles.PositionHandle(position, rotation);
        else rotation = Handles.RotationHandle(rotation, position);
        if (EditorGUI.EndChangeCheck())
        {
            var localRotation = Quaternion.Inverse(selected.parent.rotation) * rotation;
            var offset = selectStaff ? draft.pose.staffRotation : draft.pose.bones[boneIndex].rotation;
            var next = offset * Quaternion.Inverse(before) * localRotation;
            var localPosition = selected.parent.InverseTransformPoint(position) - stage.session.StaffPosition;
            Change(() => { SetRotation(next); if (selectStaff && moveStaff) draft.pose.staffPosition = localPosition; }, "Ajustar corrida na Scene View");
        }
        if (Event.current.rawType == EventType.MouseUp) AssetDatabase.SaveAssetIfDirty(draft);
    }
}

public sealed class MageRunPoseStage : PreviewSceneStage
{
    [NonSerialized] public MageRunPoseWindow owner;
    [NonSerialized] public MageRunPoseSession session;
    public MageSchool school;
    protected override GUIContent CreateHeaderContent() => new GUIContent("Corrida — edição isolada");
    protected override bool OnOpenStage()
    {
        if (!base.OnOpenStage()) return false;
        session = new MageRunPoseSession(scene, school); return true;
    }
    protected override void OnCloseStage()
    {
        session?.Dispose(); session = null;
        if (owner != null) owner.Closed(this);
        base.OnCloseStage();
    }
}

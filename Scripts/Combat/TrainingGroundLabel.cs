using UnityEngine;

// World labels appear only near their station, keeping the practice field readable.
public sealed class TrainingGroundLabel : MonoBehaviour
{
    [SerializeField] private float visibleDistance = 8;
    private Camera viewingCamera;
    private Renderer textRenderer;
    private void Awake()
    {
        textRenderer = GetComponent<Renderer>();
        if (gameObject.scene.path != "Assets/Scenes/WizardTrainingGround.unity") return;
        var label = GetComponent<TextMesh>();
        if (label == null) return;
        label.text = label.text.Replace("Collect scrolls with F", "Magia disponível para teste")
            .Replace("Find scrolls. Learn spells.\nCollect duplicates to upgrade.\nF Collect  /  Esc Skills & hotkeys",
                "Magias disponíveis para teste.\nEsc: habilidades e atalhos.\nF: coletar o cajado da sua escola.");
    }
    private void LateUpdate()
    {
        if (viewingCamera == null) viewingCamera = Camera.main;
        if (viewingCamera == null) return;
        transform.rotation = viewingCamera.transform.rotation;
        if (textRenderer != null) textRenderer.enabled = Vector3.Distance(transform.position,viewingCamera.transform.position) < visibleDistance;
    }
}

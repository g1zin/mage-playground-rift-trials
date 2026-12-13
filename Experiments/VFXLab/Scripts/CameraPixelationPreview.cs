using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace VFXLab
{
    // Scene-local pixel presentation with optional full-resolution bloom first.
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class CameraPixelationPreview : MonoBehaviour
    {
        [SerializeField] private bool pixelated = true;
        [SerializeField, Range(2, 16)] private int blockSize = 4;
        [SerializeField] private bool preserveGlow = true;
        [SerializeField] private Shader downsampleShader;
        private Camera source;
        private RenderTexture previousTarget, output;
        private RenderTexture fullResolution;
        private Material downsample;
        private GameObject presentation;
        private RawImage display;
        private bool showControls = true;
        public bool Pixelated => pixelated;
        public int BlockSize => blockSize;
        public RenderTexture Output => output;
        public bool PreserveGlow => preserveGlow;

        private void OnEnable()
        {
            if (gameObject.scene.path != "Assets/Experiments/VFXLab/VFXLab_Firebolt.unity")
            {
                enabled = false;
                return;
            }
            source = GetComponent<Camera>();
            previousTarget = source.targetTexture;
            RenderPipelineManager.endCameraRendering += FinishCamera;
            Apply();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.pKey.wasPressedThisFrame) SetPixelation(!pixelated);
            if (keyboard.hKey.wasPressedThisFrame) showControls = !showControls;
            if (keyboard.leftBracketKey.wasPressedThisFrame) SetBlockSize(blockSize - 1);
            if (keyboard.rightBracketKey.wasPressedThisFrame) SetBlockSize(blockSize + 1);
        }
        private void LateUpdate() => Apply();
        public void SetPixelation(bool value) { pixelated = value; if (isActiveAndEnabled) Apply(); }
        public void SetBlockSize(int value) { blockSize = Mathf.Clamp(value, 2, 16); if (isActiveAndEnabled) Apply(); }
        public void SetPreserveGlow(bool value) { preserveGlow = value; if (isActiveAndEnabled) Apply(); }

        private void Apply()
        {
            if (source == null) return;
            if (!pixelated)
            {
                source.targetTexture = previousTarget;
                if (presentation != null) presentation.SetActive(false);
                ReleaseOutput();
                return;
            }
            int width = Mathf.Max(1, Mathf.RoundToInt(Screen.width / (float)blockSize));
            int height = Mathf.Max(1, Mathf.RoundToInt(Screen.height / (float)blockSize));
            if (output == null || output.width != width || output.height != height)
            {
                source.targetTexture = previousTarget;
                ReleaseOutput();
                output = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                {
                    name = "VFX Lab / pixelated camera output",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    antiAliasing = 1,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                output.Create();
            }
            if (presentation == null)
            {
                presentation = new GameObject("Pixelated camera presentation", typeof(RectTransform), typeof(Canvas));
                presentation.transform.SetParent(transform, false);
                var canvas = presentation.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = -1000;
                var image = new GameObject("Nearest-neighbor camera image", typeof(RectTransform), typeof(RawImage));
                image.transform.SetParent(presentation.transform, false);
                display = image.GetComponent<RawImage>(); display.raycastTarget = false;
                var rect = display.rectTransform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            presentation.SetActive(true);
            display.texture = output;
            if (preserveGlow && downsampleShader != null)
            {
                if (downsample == null) downsample = new Material(downsampleShader) { hideFlags = HideFlags.HideAndDontSave };
                if (fullResolution == null || fullResolution.width != Screen.width || fullResolution.height != Screen.height)
                {
                    source.targetTexture = previousTarget;
                    ReleaseFullResolution();
                    fullResolution = new RenderTexture(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height), 24, RenderTextureFormat.ARGB32)
                    {
                        name = "VFX Lab / full resolution bloom before pixelation",
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        antiAliasing = 1
                    };
                    fullResolution.Create();
                }
                source.targetTexture = fullResolution;
            }
            else
            {
                source.targetTexture = output;
                ReleaseFullResolution();
            }
        }

        private void FinishCamera(ScriptableRenderContext context, Camera renderedCamera)
        {
            if (renderedCamera != source || !pixelated || !preserveGlow || fullResolution == null || source.targetTexture != fullResolution || output == null || downsample == null) return;
            downsample.SetVector("_PixelFootprint", new Vector4(1f / output.width, 1f / output.height, 0, 0));
            var previous = RenderTexture.active;
            try { Graphics.Blit(fullResolution, output, downsample); }
            finally { RenderTexture.active = previous; }
        }

        private void OnGUI()
        {
            if (!showControls) return;
            GUILayout.BeginArea(new Rect(Mathf.Max(20, Screen.width - 260), 20, 240, 175), GUI.skin.box);
            GUILayout.Label("TESTE DE PIXELIZACAO / CAMERA");
            bool requested = GUILayout.Toggle(pixelated, "Pixelizar imagem [P]");
            if (requested != pixelated) SetPixelation(requested);
            GUILayout.Label("Tamanho do pixel: " + blockSize + " [ / ]");
            int size = Mathf.RoundToInt(GUILayout.HorizontalSlider(blockSize, 2, 16));
            if (size != blockSize) SetBlockSize(size);
            bool glow = GUILayout.Toggle(preserveGlow, "Preservar glow");
            if (glow != preserveGlow) SetPreserveGlow(glow);
            GUILayout.Label("Interface preservada / H: ocultar");
            GUILayout.EndArea();
        }
        private void ReleaseOutput()
        {
            ReleaseFullResolution();
            if (display != null) display.texture = null;
            if (output == null) return;
            output.Release(); Destroy(output); output = null;
        }
        private void OnDisable()
        {
            RenderPipelineManager.endCameraRendering -= FinishCamera;
            if (source != null) source.targetTexture = previousTarget;
            ReleaseOutput();
            if (presentation != null) Destroy(presentation);
            presentation = null; display = null;
            if (downsample != null) Destroy(downsample);
            downsample = null;
        }
        private void ReleaseFullResolution()
        {
            if (fullResolution == null) return;
            fullResolution.Release(); Destroy(fullResolution); fullResolution = null;
        }
    }
}

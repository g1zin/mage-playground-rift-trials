using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MagePlayground.Rendering
{
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class RiftPixelRenderer : MonoBehaviour
    {
        public enum ResolutionMode { PixelScale, Height180, Height270, Height360, Height540, CustomHeight }
        public enum Sampling { Point, HighlightBox }
        public enum Upscaling { NearestFullViewport }

        [Header("Rendering")]
        public bool EnablePixelRenderer = true;
        public ResolutionMode InternalResolution = ResolutionMode.PixelScale;
        [Range(2, 8)] public int PixelScale = 2;
        [Min(90)] public int CustomHeight = 270;
        public Sampling PixelFiltering = Sampling.Point;
        public Upscaling UpscaleMode = Upscaling.NearestFullViewport;
        [Range(0, 1), Tooltip("Below 1 uses a full-resolution source for an honest original/pixel blend.")]
        public float Intensity = 1;
        [Header("Optional art adjustments")]
        public bool ColorPosterization;
        [Range(4, 64)] public int ColorLevels = 24;
        public bool Dithering;
        [Range(0, .5f)] public float DitherStrength = .15f;
        public bool Outlines = true;
        [Range(.35f, 1)] public float OutlineStrength = .35f;
        [Tooltip("Tint silhouette ink with the object's already-lit color. Disable for the original dark ink.")]
        public bool AdaptiveOutlineColor = true;
        [Range(.05f, .4f), Tooltip("Fraction of the lit surface color retained in adaptive ink. Lower is darker.")]
        public float OutlineColorRetention = .22f;
        [Header("Diagnostics (runtime)")]
        [SerializeField] private Vector2Int effectiveResolution;
        [SerializeField] private Vector2Int sceneResolution;
        [SerializeField] private string activeMode = "Waiting for Rift Renderer Feature";
        [SerializeField] private string stabilization = "Fixed screen-space grid; no temporal reprojection or camera snapping";
        [SerializeField] private string subpixelCompensation = "Not applied: perspective camera and gameplay matrices are preserved";
        public Vector2Int EffectiveResolution => effectiveResolution;
        public Vector2Int SceneResolution => sceneResolution;
        public string ActiveMode => activeMode;
        public string GridStabilization => stabilization;
        public string SubpixelCompensation => subpixelCompensation;
        public RenderTexture Output => output;
        internal bool LowResolutionFrame;
        internal bool FrameSupported;
        internal Vector2Int FrameGrid;
        internal Material CompositeMaterial;
        private Material outlineMaterial;
        private Camera source;
        private RiftResolutionPass resolutionPass;
        private RiftCompositePass compositePass;
        private MageOutlinePass outlinePass;
        private RenderTexture output;
        internal RTHandle OutputHandle;

        private void OnEnable()
        {
            source = GetComponent<Camera>();
            var shader = Resources.Load<Shader>("Rendering/RiftPixelComposite");
            var outline = Resources.Load<Shader>("Rendering/PixelArtOutline");
            if (shader == null || !shader.isSupported) { activeMode = "Missing/unsupported composite shader"; return; }
            CompositeMaterial = CoreUtils.CreateEngineMaterial(shader);
            if (outline != null && outline.isSupported)
            {
                outlineMaterial = CoreUtils.CreateEngineMaterial(outline);
                outlinePass = new MageOutlinePass(outlineMaterial);
            }
            resolutionPass = new RiftResolutionPass(this);
            compositePass = new RiftCompositePass(this);
        }

        public Vector2Int ResolveResolution(int width, int height)
        {
            int requested = InternalResolution == ResolutionMode.PixelScale ? Mathf.Max(1, height / Mathf.Clamp(PixelScale, 2, 8))
                : InternalResolution == ResolutionMode.Height180 ? 180 : InternalResolution == ResolutionMode.Height270 ? 270
                : InternalResolution == ResolutionMode.Height360 ? 360 : InternalResolution == ResolutionMode.Height540 ? 540
                : Mathf.Max(90, CustomHeight);
            int h = Mathf.Min(Mathf.Max(1, height), requested);
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(width * (h / (float)Mathf.Max(1, height)))), h);
        }

        internal void Enqueue(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            FrameSupported = false;
            if (!EnablePixelRenderer || Intensity <= 0 || CompositeMaterial == null)
            {
                activeMode = CompositeMaterial == null ? "Missing/unsupported shader; original rendering" : "Disabled / original rendering";
                effectiveResolution = Vector2Int.zero;
                sceneResolution = new Vector2Int(source.pixelWidth, source.pixelHeight);
                ReleaseOutput(); return;
            }
            var data = source.GetUniversalAdditionalCameraData();
            // Unsupported views fail closed instead of altering their camera/stack.
            if (data.renderType != CameraRenderType.Base || data.cameraStack.Count != 0 || source.stereoEnabled ||
                source.targetTexture != null || source.rect != new Rect(0, 0, 1, 1) ||
                data.antialiasing == AntialiasingMode.TemporalAntiAliasing || renderingData.cameraData.isHDROutputActive ||
                !(data.scriptableRenderer is UniversalRenderer))
            { activeMode = "Unsupported camera target/stack/XR/TAA; original rendering"; ReleaseOutput(); return; }
            FrameGrid = ResolveResolution(source.pixelWidth, source.pixelHeight);
            effectiveResolution = FrameGrid;
            EnsureOutput();
            LowResolutionFrame = Intensity >= .999f;
            var descriptor = renderingData.cameraData.cameraTargetDescriptor;
            LowResolutionFrame &= descriptor.msaaSamples == 1;
            if (LowResolutionFrame)
            {
                descriptor.width = FrameGrid.x; descriptor.height = FrameGrid.y;
                renderingData.cameraData.cameraTargetDescriptor = descriptor;
            }
            CompositeMaterial.SetVector("_RiftGrid", new Vector4(FrameGrid.x, FrameGrid.y, 1f / FrameGrid.x, 1f / FrameGrid.y));
            CompositeMaterial.SetFloat("_RiftIntensity", Mathf.Clamp01(Intensity));
            CompositeMaterial.SetFloat("_RiftPosterize", ColorPosterization ? 1 : 0);
            CompositeMaterial.SetFloat("_RiftLevels", Mathf.Clamp(ColorLevels, 4, 64));
            CompositeMaterial.SetFloat("_RiftDither", Dithering ? Mathf.Clamp(DitherStrength, 0, .5f) : 0);
            CompositeMaterial.SetFloat("_RiftBox", PixelFiltering == Sampling.HighlightBox ? 1 : 0);
            renderer.EnqueuePass(resolutionPass);
            if (Outlines && outlinePass != null)
            {
                outlineMaterial.SetVector("_PixelGrid", new Vector4(FrameGrid.x, FrameGrid.y, 1f / FrameGrid.x, 1f / FrameGrid.y));
                outlineMaterial.SetFloat("_OutlineStrength", Mathf.Clamp(OutlineStrength, .35f, 1) * Intensity);
                outlineMaterial.SetFloat("_AdaptiveOutlineColor", AdaptiveOutlineColor ? 1 : 0);
                outlineMaterial.SetFloat("_OutlineColorRetention", Mathf.Clamp(OutlineColorRetention, .05f, .4f));
                renderer.EnqueuePass(outlinePass);
            }
            renderer.EnqueuePass(compositePass);
        }

        internal void SetFrameMode(bool low, int width, int height)
        {
            sceneResolution = new Vector2Int(width, height);
            activeMode = low ? "URP Render Graph / native low-resolution world / nearest upscale"
                : "URP Render Graph / full-resolution source / intensity blend";
            FrameSupported = true;
        }

        private void EnsureOutput()
        {
            if (output != null && output.width == FrameGrid.x && output.height == FrameGrid.y) return;
            ReleaseOutput();
            output = new RenderTexture(FrameGrid.x, FrameGrid.y, 0, RenderTextureFormat.ARGB32)
            { name = "Rift / diagnostic pixel output", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            output.Create(); OutputHandle = RTHandles.Alloc(output);
        }
        private void ReleaseOutput()
        {
            OutputHandle?.Release(); OutputHandle = null;
            if (output == null) return;
            output.Release(); Destroy(output); output = null;
        }
        private void OnDisable()
        {
            ReleaseOutput();
            CoreUtils.Destroy(CompositeMaterial); CompositeMaterial = null;
            CoreUtils.Destroy(outlineMaterial); outlineMaterial = null;
            activeMode = "Disabled / original rendering";
        }
    }
}

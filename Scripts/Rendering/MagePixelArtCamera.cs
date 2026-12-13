using UnityEngine;

namespace MagePlayground.Rendering
{
    // Compatibility adapter: keep this script's GUID and serialized/API entry points.
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class MagePixelArtCamera : MonoBehaviour
    {
        [SerializeField] private bool pixelated = true;
        [SerializeField, Range(2, 8)] private int blockSize = 2;
        [SerializeField] private bool preserveGlow = true;
        [SerializeField, HideInInspector] private Shader downsampleShader;
        private RiftPixelRenderer renderer;
        public bool Pixelated => renderer != null && renderer.EnablePixelRenderer;
        public int BlockSize => blockSize;
        public RenderTexture Output => renderer != null ? renderer.Output : null;
        public bool PreserveGlow => preserveGlow;

        private void OnEnable()
        {
            renderer = GetComponent<RiftPixelRenderer>();
            if (renderer == null) renderer = gameObject.AddComponent<RiftPixelRenderer>();
            MageGraphicsSettings.Changed += RefreshPreference;
            RefreshPreference();
        }
        private void RefreshPreference()
        {
            pixelated = MageGraphicsSettings.PixelArtEnabled;
            bool changedScale = blockSize != MageGraphicsSettings.PixelBlockSize;
            blockSize = MageGraphicsSettings.PixelBlockSize;
            renderer.EnablePixelRenderer = pixelated;
            renderer.PixelScale = blockSize;
            if (changedScale) renderer.InternalResolution = RiftPixelRenderer.ResolutionMode.PixelScale;
            renderer.Outlines = MageGraphicsSettings.OutlinesEnabled;
            renderer.OutlineStrength = MageGraphicsSettings.OutlineStrength;
        }
        public void SetPixelation(bool value) { pixelated = value; if (renderer != null) renderer.EnablePixelRenderer = value; }
        public void SetBlockSize(int value)
        {
            blockSize = Mathf.Clamp(value, 2, 8);
            if (renderer != null) { renderer.PixelScale = blockSize; renderer.InternalResolution = RiftPixelRenderer.ResolutionMode.PixelScale; }
        }
        public void SetPreserveGlow(bool value) { preserveGlow = value; } // Bloom remains in the URP post-process chain.
        private void OnDisable()
        {
            MageGraphicsSettings.Changed -= RefreshPreference;
            if (renderer != null) renderer.EnablePixelRenderer = false;
        }
    }
}

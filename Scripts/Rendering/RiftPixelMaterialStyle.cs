using System.Collections.Generic;
using UnityEngine;

namespace MagePlayground.Rendering
{
    // Explicit opt-in on selected environmental renderers. Never edits asset data.
    [DisallowMultipleComponent]
    public sealed class RiftPixelMaterialStyle : MonoBehaviour
    {
        public Renderer Target;
        [Tooltip("Optional explicit owner; otherwise uses the tagged main camera. Disabling that pixel renderer restores materials too.")]
        public RiftPixelRenderer PixelRenderer;
        [Range(8, 256)] public int TextureGrid = 64;
        [Range(0, 1)] public float Intensity;
        [SerializeField] private string diagnostic = "Disabled (intensity 0)";
        public string Diagnostic => diagnostic;
        private Material[] originals, installed;
        private readonly List<Object> generated = new List<Object>();
        private float previousIntensity = -1;
        private int previousGrid;
        private Renderer previousTarget;
        private bool previousActive;

        private bool RendererActive()
        {
            if (PixelRenderer == null && Camera.main != null) PixelRenderer = Camera.main.GetComponent<RiftPixelRenderer>();
            return PixelRenderer != null && PixelRenderer.isActiveAndEnabled && PixelRenderer.EnablePixelRenderer && PixelRenderer.Intensity > 0;
        }

        private void Update()
        {
            if (RendererActive() != previousActive || Target != previousTarget || TextureGrid != previousGrid || !Mathf.Approximately(Intensity, previousIntensity)) Rebuild();
        }
        public void Rebuild()
        {
            Restore();
            previousTarget = Target; previousGrid = TextureGrid; previousIntensity = Intensity;
            previousActive = RendererActive();
            if (!previousActive || Target == null || Intensity <= 0) { diagnostic = "Disabled / original materials"; return; }
            var shader = Resources.Load<Shader>("Rendering/RiftMaterialPixelBake");
            if (shader == null || !shader.isSupported) { diagnostic = "Pixel bake shader unavailable"; return; }
            originals = Target.sharedMaterials;
            installed = (Material[])originals.Clone();
            var bake = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            int count = 0;
            try
            {
                for (int i = 0; i < originals.Length; i++)
                {
                    var original = originals[i];
                    // Keep transparency, alpha silhouettes and specialized shaders untouched.
                    if (original == null || original.shader.name != "Universal Render Pipeline/Lit" ||
                        original.GetFloat("_Surface") != 0 || original.GetFloat("_AlphaClip") != 0 ||
                        !(original.GetTexture("_BaseMap") is Texture2D texture)) continue;
                    int width = Mathf.Min(2048, texture.width), height = Mathf.Min(2048, texture.height);
                    var result = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    {
                        name = "Rift / optional environmental base color",
                        filterMode = FilterMode.Point, wrapMode = texture.wrapMode,
                        useMipMap = true, autoGenerateMips = true, anisoLevel = 1
                    };
                    result.Create();
                    bake.SetVector("_RiftTextureGrid", new Vector4(Mathf.Clamp(TextureGrid, 8, 256), Mathf.Max(1, Mathf.RoundToInt(TextureGrid * height / (float)width)), 0, 0));
                    bake.SetFloat("_RiftMaterialIntensity", Mathf.Clamp01(Intensity));
                    var active = RenderTexture.active;
                    try { Graphics.Blit(texture, result, bake); }
                    finally { RenderTexture.active = active; }
                    var copy = new Material(original) { name = original.name + " / Rift runtime copy", hideFlags = HideFlags.HideAndDontSave };
                    copy.SetTexture("_BaseMap", result);
                    installed[i] = copy; generated.Add(copy); generated.Add(result); count++;
                }
            }
            finally { Destroy(bake); }
            Target.sharedMaterials = installed;
            diagnostic = count > 0 ? count + " opaque textured materials styled; mipmaps retained"
                : "No eligible opaque textured URP/Lit materials; originals preserved";
        }
        private void Restore()
        {
            if (previousTarget != null && originals != null && installed != null)
            {
                var current = previousTarget.sharedMaterials;
                // Do not overwrite material edits made by another system while enabled.
                for (int i = 0; i < Mathf.Min(current.Length, installed.Length); i++)
                    if (current[i] == installed[i]) current[i] = originals[i];
                previousTarget.sharedMaterials = current;
            }
            foreach (var item in generated)
            {
                if (item is RenderTexture texture) texture.Release();
                if (item != null) Destroy(item);
            }
            generated.Clear(); originals = installed = null;
        }
        private void OnEnable() { previousIntensity = -1; }
        private void OnDisable() { Restore(); diagnostic = "Disabled / original materials"; }
    }
}

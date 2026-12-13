using UnityEngine.Rendering.Universal;

namespace MagePlayground.Rendering
{
    // The feature itself has no effect without an enabled per-camera component.
    public sealed class RiftPixelRendererFeature : ScriptableRendererFeature
    {
        public override void Create() { }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData.camera;
            if (camera.cameraType != UnityEngine.CameraType.Game) return;
            var effect = camera.GetComponent<RiftPixelRenderer>();
            if (effect != null && effect.isActiveAndEnabled) effect.Enqueue(renderer, ref renderingData);
        }
    }
}

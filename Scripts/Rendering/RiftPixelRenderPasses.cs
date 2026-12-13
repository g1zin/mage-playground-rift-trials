using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace MagePlayground.Rendering
{
    // Change only this frame's GPU resources, never the gameplay Camera component.
    internal sealed class RiftResolutionPass : ScriptableRenderPass
    {
        private readonly RiftPixelRenderer owner;
        public RiftResolutionPass(RiftPixelRenderer owner)
        {
            this.owner = owner;
            renderPassEvent = RenderPassEvent.BeforeRendering;
            requiresIntermediateTexture = true;
        }
        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            var camera = frame.Get<UniversalCameraData>();
            if (resources.isActiveTargetBackBuffer) return;
            var descriptor = camera.cameraTargetDescriptor;
            // AA/MSAA-free PC renderer is the audited target. Do not reconfigure
            // cameras/pipeline or guess at deferred/MSAA/TAA compatibility.
            bool low = owner.LowResolutionFrame && descriptor.msaaSamples == 1;
            if (low)
            {
                var size = owner.FrameGrid;
                descriptor.width = size.x; descriptor.height = size.y;
                camera.cameraTargetDescriptor = descriptor;
                camera.scaledWidth = size.x; camera.scaledHeight = size.y;
            }
            // Render-only AA state. The Camera/AdditionalCameraData stay unchanged.
            camera.antialiasing = AntialiasingMode.None;
            var actualColor = graph.GetTextureDesc(resources.cameraColor);
            owner.SetFrameMode(low, actualColor.width, actualColor.height);
        }
    }

    internal sealed class RiftCompositePass : ScriptableRenderPass
    {
        private readonly RiftPixelRenderer owner;
        public RiftCompositePass(RiftPixelRenderer owner)
        {
            this.owner = owner;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }
        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            if (!owner.FrameSupported) return;
            var resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            var source = resources.activeColorTexture;
            // Keep the former Output API useful for captures without a second camera.
            var capture = graph.ImportTexture(owner.OutputHandle);
            Blit(graph, source, capture, "Rift / diagnostic low-resolution capture");
            Blit(graph, source, resources.backBufferColor, "Rift / nearest presentation before native UI");
            resources.SwitchActiveTexturesToBackbuffer();
        }
        private class PassData { public TextureHandle source, destination; public Material material; }
        private void Blit(RenderGraph graph, TextureHandle source, TextureHandle destination, string name)
        {
            using (var builder = graph.AddRasterRenderPass<PassData>(name, out var data))
            {
                data.source = source; data.destination = destination; data.material = owner.CompositeMaterial;
                builder.UseTexture(source);
                builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) =>
                {
                    bool flip = context.GetTextureUVOrigin(pass.source) != context.GetTextureUVOrigin(pass.destination);
                    var scaleBias = flip ? new Vector4(1, -1, 0, 1) : new Vector4(1, 1, 0, 0);
                    Blitter.BlitTexture(context.cmd, pass.source, scaleBias, pass.material, 0);
                });
            }
        }
    }
}

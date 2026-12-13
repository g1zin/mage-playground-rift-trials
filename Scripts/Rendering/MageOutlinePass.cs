using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace MagePlayground.Rendering
{
    // Per-camera runtime pass. No renderer/pipeline assets are changed.
    internal sealed class MageOutlinePass : ScriptableRenderPass
    {
        private readonly Material material;
        public MageOutlinePass(Material material)
        {
            this.material = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            requiresIntermediateTexture = true;
        }

        private class PassData
        {
            public TextureHandle color;
            public Material material;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid()) return;
            var descriptor = graph.GetTextureDesc(resources.activeColorTexture);
            descriptor.name = "Mage / opaque color before outlines";
            descriptor.clearBuffer = false;
            var copy = graph.CreateTexture(descriptor);
            graph.AddBlitPass(resources.activeColorTexture, copy, Vector2.one, Vector2.zero,
                passName: "Mage / preserve opaque color");
            using (var builder = graph.AddRasterRenderPass<PassData>("Mage / pixel contours", out var data))
            {
                data.color = copy;
                data.material = material;
                builder.UseTexture(copy);
                builder.UseTexture(resources.cameraDepthTexture);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) =>
                    Blitter.BlitTexture(context.cmd, pass.color, new Vector4(1, 1, 0, 0), pass.material, 0));
            }
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

// Print the finished carriage, including faces and echoes, before overlay UI.
// Only enqueue for this ride's camera. The panel has its own portrait exposure.
internal sealed class RushHourInkPass : ScriptableRenderPass
{
    readonly Camera ride;
    readonly Material material;
    float strength;

    public RushHourInkPass(Camera ride)
    {
        this.ride = ride;
        material = new Material(Resources.Load<Shader>("CarriageInk"));
        renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        requiresIntermediateTexture = true;
        RenderPipelineManager.beginCameraRendering += Enqueue;
    }

    public void SetStrength(float next)
    {
        if (next == strength) return;
        strength = next;
        material.SetFloat("_Strength", strength);
    }

    void Enqueue(ScriptableRenderContext context, Camera camera)
    {
        if (camera == ride && strength > 0)
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
    {
        var buffers = frame.Get<UniversalResourceData>();
        if (buffers.isActiveTargetBackBuffer) return;
        var source = buffers.activeColorTexture;
        var desc = graph.GetTextureDesc(source);
        desc.name = "Carriage ink";
        desc.clearBuffer = false;
        var printed = graph.CreateTexture(desc);
        graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, printed, material, 0),
            passName: "Carriage ink");
        buffers.cameraColor = printed;
    }

    public void Dispose()
    {
        RenderPipelineManager.beginCameraRendering -= Enqueue;
        Object.Destroy(material);
    }
}

using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The inputs every scene pass reads when it adds itself to a frame's graph.
/// </summary>
/// <param name="Graph">The frame's render graph.</param>
/// <param name="Pipelines">The pipeline cache the passes draw with.</param>
/// <param name="FrameConstants">The frame's <see cref="Gpu.FrameConstants"/> in the upload ring, bound at <c>b1</c>.</param>
/// <param name="Context">The frame's render context.</param>
public sealed record ScenePass(RenderGraph Graph, PipelineLibrary Pipelines, UploadAllocation FrameConstants, RenderContext Context);

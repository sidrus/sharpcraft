namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A pass in a render graph description.
/// </summary>
/// <param name="Name">The debug name.</param>
/// <param name="Textures">The texture uses in declaration order.</param>
/// <param name="Buffers">The buffer uses in declaration order.</param>
/// <param name="Colors">The color attachments in declaration order.</param>
/// <param name="Depth">The depth attachment, or null.</param>
/// <param name="HasSideEffects">Whether the pass is never culled.</param>
/// <param name="Execute">The lambda that records the pass's commands.</param>
public sealed record GraphPass(
    string Name,
    IReadOnlyList<GraphTextureUse> Textures,
    IReadOnlyList<GraphBufferUse> Buffers,
    IReadOnlyList<GraphColorAttachment> Colors,
    GraphDepthAttachment? Depth,
    bool HasSideEffects,
    Action<PassContext> Execute);

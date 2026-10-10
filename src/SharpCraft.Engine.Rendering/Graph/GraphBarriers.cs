namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// One batch of barriers, issued together.
/// </summary>
/// <param name="Textures">The texture barriers.</param>
/// <param name="Buffers">The buffer barriers.</param>
public sealed record GraphBarriers(IReadOnlyList<GraphTextureBarrier> Textures, IReadOnlyList<GraphBufferBarrier> Buffers);

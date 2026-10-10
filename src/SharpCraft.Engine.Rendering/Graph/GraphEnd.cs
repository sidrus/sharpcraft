namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The barriers after the last pass and the end states of imports without a final state.
/// </summary>
/// <param name="Barriers">The final barriers.</param>
/// <param name="Textures">The texture end states.</param>
/// <param name="Buffers">The buffer end states.</param>
internal sealed record GraphEnd(GraphBarriers Barriers, IReadOnlyList<TextureEndState> Textures, IReadOnlyList<BufferEndState> Buffers);

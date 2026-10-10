namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The result of compiling a render graph, ready for the executor.
/// </summary>
/// <param name="Passes">The surviving passes in execution order.</param>
/// <param name="FinalBarriers">The barriers issued after the last pass.</param>
/// <param name="TransientTextures">The transient textures the surviving passes use.</param>
/// <param name="TransientBuffers">The transient buffers the surviving passes use.</param>
/// <param name="TextureEndStates">The end states of imported textures without a final state.</param>
/// <param name="BufferEndStates">The end states of imported buffers without a final state.</param>
public sealed record CompiledGraph(
    IReadOnlyList<CompiledPass> Passes,
    GraphBarriers FinalBarriers,
    IReadOnlyList<TransientTexture> TransientTextures,
    IReadOnlyList<TransientBuffer> TransientBuffers,
    IReadOnlyList<TextureEndState> TextureEndStates,
    IReadOnlyList<BufferEndState> BufferEndStates);

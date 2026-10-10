namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Thrown when a pool slot was removed or was never handed out.
/// </summary>
/// <param name="index">The rejected slot index.</param>
/// <param name="generation">The rejected slot generation.</param>
public sealed class StaleHandleException(uint index, uint generation)
    : Exception($"Handle {index} generation {generation} is stale or was never allocated.")
{
    /// <summary>
    /// The rejected slot index.
    /// </summary>
    public uint Index { get; } = index;

    /// <summary>
    /// The rejected slot generation.
    /// </summary>
    public uint Generation { get; } = generation;
}

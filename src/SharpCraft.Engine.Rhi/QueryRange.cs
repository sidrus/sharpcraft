namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A contiguous run of query slots.
/// </summary>
/// <param name="First">The first slot.</param>
/// <param name="Count">The number of slots.</param>
public readonly record struct QueryRange(int First, int Count);

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Thrown when every index of a descriptor heap is allocated.
/// </summary>
/// <param name="capacity">The heap's descriptor count.</param>
public sealed class DescriptorHeapExhaustedException(int capacity)
    : Exception($"All {capacity} descriptors of the heap are allocated.")
{
    /// <summary>
    /// The heap's descriptor count.
    /// </summary>
    public int Capacity { get; } = capacity;
}

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Thrown when an upload ring slice is entered before the GPU finished the frame that last wrote it.
/// </summary>
/// <param name="slice">The slice the ring tried to enter.</param>
/// <param name="pendingFenceValue">The fence value the slice is still waiting on.</param>
public sealed class UploadSlicePendingException(int slice, ulong pendingFenceValue)
    : Exception($"Upload slice {slice} is still in use until fence value {pendingFenceValue} completes.")
{
    /// <summary>
    /// The slice the ring tried to enter.
    /// </summary>
    public int Slice { get; } = slice;

    /// <summary>
    /// The fence value the slice is still waiting on.
    /// </summary>
    public ulong PendingFenceValue { get; } = pendingFenceValue;
}

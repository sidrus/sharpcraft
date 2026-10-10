namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Thrown when the current upload ring slice lacks room for an allocation.
/// </summary>
/// <param name="requested">The requested byte count.</param>
/// <param name="available">The bytes left in the slice after alignment.</param>
public sealed class UploadRingExhaustedException(long requested, long available)
    : Exception($"Upload slice has {available} bytes left but {requested} were requested.")
{
    /// <summary>
    /// The requested byte count.
    /// </summary>
    public long Requested { get; } = requested;

    /// <summary>
    /// The bytes left in the slice after alignment.
    /// </summary>
    public long Available { get; } = available;
}

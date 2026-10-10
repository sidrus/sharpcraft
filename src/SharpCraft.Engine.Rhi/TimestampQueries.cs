namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The per-frame GPU timestamp query slots.
/// </summary>
public static class TimestampQueries
{
    /// <summary>
    /// The number of timestamp slots each frame owns.
    /// </summary>
    public const int Capacity = 256;
}

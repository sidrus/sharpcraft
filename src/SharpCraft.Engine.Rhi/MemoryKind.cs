namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The memory a buffer lives in.
/// </summary>
public enum MemoryKind
{
    /// <summary>
    /// GPU-local memory that the CPU cannot map.
    /// </summary>
    DeviceLocal,

    /// <summary>
    /// Persistently mapped memory the CPU writes and the GPU reads.
    /// </summary>
    Upload,

    /// <summary>
    /// Persistently mapped memory the GPU writes and the CPU reads.
    /// </summary>
    Readback
}

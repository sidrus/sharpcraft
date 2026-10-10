namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Why a device could not be created.
/// </summary>
public enum GpuDeviceUnavailableReason
{
    /// <summary>
    /// No adapter of the requested kind exists.
    /// </summary>
    NoAdapter,

    /// <summary>
    /// The adapter lacks a required capability.
    /// </summary>
    MissingCapabilities,

    /// <summary>
    /// The native API failed to create the device.
    /// </summary>
    CreationFailed
}

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Thrown when a backend cannot create a device.
/// </summary>
/// <param name="reason">Why the device could not be created.</param>
/// <param name="missingCapabilities">The required capabilities the adapter lacks.</param>
public sealed class GpuDeviceUnavailableException(GpuDeviceUnavailableReason reason, IReadOnlyList<string> missingCapabilities)
    : Exception($"GPU device unavailable ({reason}). Missing capabilities: [{string.Join(", ", missingCapabilities)}].")
{
    /// <summary>
    /// Why the device could not be created.
    /// </summary>
    public GpuDeviceUnavailableReason Reason { get; } = reason;

    /// <summary>
    /// The required capabilities the adapter lacks.
    /// </summary>
    public IReadOnlyList<string> MissingCapabilities { get; } = missingCapabilities;
}

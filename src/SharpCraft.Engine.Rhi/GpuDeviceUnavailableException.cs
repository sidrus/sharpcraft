namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Thrown when a backend cannot create a device.
/// </summary>
public sealed class GpuDeviceUnavailableException : Exception
{
    /// <summary>
    /// Creates the exception for an adapter that is absent or lacks capabilities.
    /// </summary>
    /// <param name="reason">Why the device could not be created.</param>
    /// <param name="missingCapabilities">The required capabilities the adapter lacks.</param>
    public GpuDeviceUnavailableException(GpuDeviceUnavailableReason reason, IReadOnlyList<string> missingCapabilities)
        : base(FormatMessage(reason, missingCapabilities))
    {
        Reason = reason;
        MissingCapabilities = missingCapabilities;
    }

    /// <summary>
    /// Creates the exception for a native creation call that failed.
    /// </summary>
    /// <param name="innerException">The native failure.</param>
    public GpuDeviceUnavailableException(Exception innerException)
        : base(FormatMessage(GpuDeviceUnavailableReason.CreationFailed, []), innerException)
    {
        Reason = GpuDeviceUnavailableReason.CreationFailed;
        MissingCapabilities = [];
    }

    /// <summary>
    /// Why the device could not be created.
    /// </summary>
    public GpuDeviceUnavailableReason Reason { get; }

    /// <summary>
    /// The required capabilities the adapter lacks.
    /// </summary>
    public IReadOnlyList<string> MissingCapabilities { get; }

    private static string FormatMessage(GpuDeviceUnavailableReason reason, IReadOnlyList<string> missingCapabilities) =>
        $"GPU device unavailable ({reason}). Missing capabilities: [{string.Join(", ", missingCapabilities)}].";
}

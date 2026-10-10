using Microsoft.Extensions.Logging;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// Chooses the adapter GPU tests run on.
/// </summary>
/// <param name="logger">Records a fallback to the software adapter.</param>
public sealed partial class GpuDeviceSelection(ILogger<GpuDeviceSelection> logger)
{
    /// <summary>
    /// Reads the adapter kind from the value of <c>SHARPCRAFT_GPU_DEVICE</c>.
    /// </summary>
    /// <param name="value">The variable's value, or <see langword="null"/> when it is unset.</param>
    /// <returns><see cref="GpuAdapterKind.Hardware"/> when unset, otherwise the named adapter kind.</returns>
    /// <exception cref="ArgumentException">The value names no adapter kind.</exception>
    public static GpuAdapterKind ParseAdapter(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return GpuAdapterKind.Hardware;
        }

        return Enum.TryParse<GpuAdapterKind>(value, true, out var adapter) && Enum.IsDefined(adapter)
            ? adapter
            : throw new ArgumentException($"SHARPCRAFT_GPU_DEVICE must be 'hardware' or 'software', not '{value}'.", nameof(value));
    }

    /// <summary>
    /// Creates a device on the requested adapter, using the software adapter when hardware is requested and the backend has none.
    /// </summary>
    /// <param name="requested">The requested adapter kind.</param>
    /// <param name="create">Creates the backend's device on an adapter kind.</param>
    /// <returns>The device.</returns>
    public IGpuDevice Create(GpuAdapterKind requested, Func<GpuAdapterKind, IGpuDevice> create)
    {
        try
        {
            return create(requested);
        }
        catch (GpuDeviceUnavailableException exception) when (requested == GpuAdapterKind.Hardware && exception.Reason == GpuDeviceUnavailableReason.NoAdapter)
        {
            LogSoftwareFallback(exception);
            return create(GpuAdapterKind.Software);
        }
    }
}

using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// An uploaded occupancy clipmap and its raw shader resource view.
/// </summary>
/// <param name="device">The device that owns the buffer.</param>
/// <param name="buffer">The device-local buffer.</param>
/// <param name="view">The raw view of the whole buffer.</param>
public sealed class OccupancyBuffer(IGpuDevice device, BufferHandle buffer, BindlessIndex view) : IDisposable
{
    /// <summary>
    /// The bindless index of the raw view.
    /// </summary>
    public uint Index => view.Value;

    /// <summary>
    /// Releases the view and the buffer.
    /// </summary>
    public void Dispose()
    {
        device.Release(view);
        device.Release(buffer);
    }
}

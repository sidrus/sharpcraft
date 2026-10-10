using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// Reads back the <c>float4</c> values a compute probe stores into a raw storage buffer.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class StorageBufferReadback(IGpuDevice device)
{
    private const int ElementSize = 16;

    /// <summary>
    /// Creates a raw storage buffer of <paramref name="count"/> elements, lets <paramref name="record"/> record the dispatch with the buffer's heap index in a frame of its own, waits for the device to idle, and returns the stored values.
    /// Call between frames.
    /// </summary>
    public Vector4[] Read(int count, Action<ICommandList, BindlessIndex> record)
    {
        var size = count * ElementSize;
        var buffer = device.CreateBuffer(new BufferDesc(size, 0, BufferUsage.UnorderedAccess | BufferUsage.CopySource, MemoryKind.DeviceLocal), "Probe storage");
        var readback = device.CreateBuffer(new BufferDesc(size, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Probe readback");
        var view = device.CreateUnorderedAccessView(buffer, new BufferViewDesc(BufferViewKind.Raw, 0, size));

        var commands = device.BeginFrame();
        record(commands, view);
        commands.Barrier(
            [],
            [new BufferBarrier(buffer, BarrierSync.ComputeShading, BarrierSync.Copy, BarrierAccess.UnorderedAccess, BarrierAccess.CopySource)],
            []);
        commands.CopyBuffer(buffer, 0, readback, 0, size);
        device.EndFrame(commands);
        device.WaitIdle();
        var values = MemoryMarshal.Cast<byte, Vector4>(device.MapBuffer(readback)).ToArray();

        device.Release(view);
        device.Release(buffer);
        device.Release(readback);
        return values;
    }
}

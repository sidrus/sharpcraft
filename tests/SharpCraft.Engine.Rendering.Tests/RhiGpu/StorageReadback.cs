using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Runs a compute probe that stores one <c>float4</c> at byte 0 of a <c>RWByteAddressBuffer</c> and reads it back.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class StorageReadback(IGpuDevice device)
{
    private const int Size = 16;

    /// <summary>
    /// Records the probe in a frame of its own, waits for the device to idle, and returns the stored value.
    /// </summary>
    /// <param name="record">Records the dispatch, given the command list and the storage buffer's heap index.</param>
    /// <returns>The <c>float4</c> the probe stored.</returns>
    public Vector4 Read(Action<ICommandList, uint> record)
    {
        var buffer = device.CreateBuffer(new BufferDesc(Size, 0, BufferUsage.UnorderedAccess | BufferUsage.CopySource, MemoryKind.DeviceLocal), "Probe storage");
        var readback = device.CreateBuffer(new BufferDesc(Size, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Probe readback");
        var view = device.CreateUnorderedAccessView(buffer, new BufferViewDesc(BufferViewKind.Raw, 0, Size));

        var commands = device.BeginFrame();
        record(commands, view.Value);
        commands.Barrier(
            [],
            [new BufferBarrier(buffer, BarrierSync.ComputeShading, BarrierSync.Copy, BarrierAccess.UnorderedAccess, BarrierAccess.CopySource)],
            []);
        commands.CopyBuffer(buffer, 0, readback, 0, Size);
        device.EndFrame(commands);
        device.WaitIdle();
        var value = MemoryMarshal.Read<Vector4>(device.MapBuffer(readback));
        device.Release(view);
        device.Release(buffer);
        device.Release(readback);
        return value;
    }
}

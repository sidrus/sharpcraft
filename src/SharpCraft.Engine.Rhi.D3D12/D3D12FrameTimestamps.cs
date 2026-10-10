using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// The timestamp query heap, readback buffer, and written slots of one frame slot.
/// </summary>
/// <param name="heap">The timestamp query heap of <see cref="TimestampQueries.Capacity"/> queries.</param>
/// <param name="readback">The readback buffer the written queries resolve into, one 8-byte tick per slot.</param>
internal sealed class D3D12FrameTimestamps(ID3D12QueryHeap heap, BufferHandle readback)
{
    /// <summary>
    /// The timestamp query heap.
    /// </summary>
    public ID3D12QueryHeap Heap { get; } = heap;

    /// <summary>
    /// The readback buffer, indexed by slot.
    /// </summary>
    public BufferHandle Readback { get; } = readback;

    /// <summary>
    /// The slots the frame recorded in this slot wrote.
    /// </summary>
    public TimestampWrites Writes { get; } = new();

    /// <summary>
    /// The number of the frame last recorded in this slot, or 0 when none has been.
    /// </summary>
    public ulong FrameNumber { get; set; }
}

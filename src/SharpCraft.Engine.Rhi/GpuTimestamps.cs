namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The timestamp ticks of one completed frame.
/// </summary>
/// <param name="FrameNumber">The frame's <see cref="ICommandList.FrameNumber"/>, or 0 before any frame has completed.</param>
/// <param name="Ticks">The <see cref="TimestampQueries.Capacity"/> ticks by slot, 0 for every slot the frame did not write.</param>
public sealed record GpuTimestamps(ulong FrameNumber, IReadOnlyList<ulong> Ticks);

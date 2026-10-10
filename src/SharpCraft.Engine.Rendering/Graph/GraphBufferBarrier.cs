using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A barrier over a graph buffer.
/// </summary>
/// <param name="Buffer">The buffer's index in the graph.</param>
/// <param name="SyncBefore">The stages that must finish first.</param>
/// <param name="SyncAfter">The stages that wait.</param>
/// <param name="AccessBefore">The accesses before the barrier.</param>
/// <param name="AccessAfter">The accesses after the barrier.</param>
public readonly record struct GraphBufferBarrier(int Buffer, BarrierSync SyncBefore, BarrierSync SyncAfter, BarrierAccess AccessBefore, BarrierAccess AccessAfter);

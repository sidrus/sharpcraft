namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A memory barrier over every resource.
/// </summary>
/// <param name="SyncBefore">The stages that must finish first.</param>
/// <param name="SyncAfter">The stages that wait.</param>
/// <param name="AccessBefore">The writes made available.</param>
/// <param name="AccessAfter">The accesses the writes become visible to.</param>
public readonly record struct GlobalBarrier(BarrierSync SyncBefore, BarrierSync SyncAfter, BarrierAccess AccessBefore, BarrierAccess AccessAfter);

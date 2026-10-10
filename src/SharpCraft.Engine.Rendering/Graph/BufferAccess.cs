using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The synchronization and access of a buffer use.
/// </summary>
/// <param name="Sync">The stages that use the buffer.</param>
/// <param name="Access">The memory access.</param>
public readonly record struct BufferAccess(BarrierSync Sync, BarrierAccess Access);

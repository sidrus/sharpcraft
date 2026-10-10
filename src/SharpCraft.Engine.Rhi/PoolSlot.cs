namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A generation-checked slot in a <see cref="HandlePool{T}"/>.
/// </summary>
/// <param name="Index">The slot index.</param>
/// <param name="Generation">The slot generation when the item was added.</param>
public readonly record struct PoolSlot(uint Index, uint Generation);

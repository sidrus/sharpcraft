namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A generation-checked reference to a device buffer.
/// </summary>
/// <param name="Index">The slot in the device's buffer pool.</param>
/// <param name="Generation">The slot generation, which rejects a handle whose buffer was released.</param>
public readonly record struct BufferHandle(uint Index, uint Generation);

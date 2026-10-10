namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A generation-checked reference to a device texture.
/// </summary>
/// <param name="Index">The slot in the device's texture pool.</param>
/// <param name="Generation">The slot generation, which rejects a handle whose texture was released.</param>
public readonly record struct TextureHandle(uint Index, uint Generation);

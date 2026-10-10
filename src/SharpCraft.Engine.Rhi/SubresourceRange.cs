namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A contiguous run of mip levels over a contiguous run of layers.
/// </summary>
/// <param name="FirstMip">The first mip level.</param>
/// <param name="MipCount">The number of mip levels.</param>
/// <param name="FirstLayer">The first layer.</param>
/// <param name="LayerCount">The number of layers.</param>
public readonly record struct SubresourceRange(int FirstMip, int MipCount, int FirstLayer = 0, int LayerCount = 1);

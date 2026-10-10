namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A contiguous run of mip levels.
/// </summary>
/// <param name="FirstMip">The first mip level.</param>
/// <param name="MipCount">The number of mip levels.</param>
public readonly record struct SubresourceRange(int FirstMip, int MipCount);

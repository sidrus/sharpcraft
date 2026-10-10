namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes a shader view of a texture's mips.
/// </summary>
/// <param name="Format">The format the view reads or writes.</param>
/// <param name="MostDetailedMip">The first mip in the view.</param>
/// <param name="MipCount">The number of mips in the view.</param>
public sealed record TextureViewDesc(Format Format, int MostDetailedMip, int MipCount);

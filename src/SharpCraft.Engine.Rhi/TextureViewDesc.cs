namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes a shader view of a range of a texture's mips and layers.
/// </summary>
/// <param name="Format">The format the view reads or writes.</param>
/// <param name="MostDetailedMip">The first mip in the view.</param>
/// <param name="MipCount">The number of mips in the view.</param>
/// <param name="Dimension">How the view addresses the layers.</param>
/// <param name="FirstLayer">The first layer in the view.</param>
/// <param name="LayerCount">The number of layers in the view.</param>
public sealed record TextureViewDesc(
    Format Format,
    int MostDetailedMip,
    int MipCount,
    TextureViewDimension Dimension = TextureViewDimension.Texture2D,
    int FirstLayer = 0,
    int LayerCount = 1);

namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// A mipmapped array of square RGBA8 layers. <c>Mips[m]</c> holds every layer of mip <c>m</c> back to back, each
/// <c>max(Size &gt;&gt; m, 1)^2 * 4</c> bytes.
/// </summary>
/// <param name="Size">The width and height of mip 0 in texels.</param>
/// <param name="LayerCount">The number of layers.</param>
/// <param name="Mips">The texels of each mip, layer-major.</param>
public sealed record TextureArrayData(int Size, int LayerCount, IReadOnlyList<byte[]> Mips);

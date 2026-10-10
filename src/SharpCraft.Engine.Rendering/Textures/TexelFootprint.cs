namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// The mip-0 texels that one texel of a lower mip covers.
/// </summary>
/// <param name="Mip">The mip of the texel.</param>
/// <param name="Layer">The layer of the texel.</param>
/// <param name="Offsets">The byte offsets of the covered texels in the mip-0 layer.</param>
/// <param name="Destination">The byte offset of the texel in its mip.</param>
internal readonly record struct TexelFootprint(int Mip, int Layer, int[] Offsets, int Destination);

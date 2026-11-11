namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// The texture array layer of a block material and whether the material tiles vertically.
/// </summary>
/// <param name="Index">The layer, shared by the albedo, normal, and specular arrays.</param>
/// <param name="TilesVertically">Whether the material's bottom row continues into its top row.</param>
public sealed record BlockTextureLayer(int Index, bool TilesVertically);

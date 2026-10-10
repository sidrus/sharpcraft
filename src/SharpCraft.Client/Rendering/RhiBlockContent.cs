using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// The GPU resources derived from the registered block textures, swapped as one on a content reload.
/// </summary>
/// <param name="Uvs">Resolves block face UVs in the packed atlas for chunk meshing.</param>
/// <param name="Atlas">The atlas layers terrain shading samples.</param>
/// <param name="HotbarTexture">The atlas albedo as a GUI texture for the hotbar.</param>
public sealed record RhiBlockContent(BlockAtlas Uvs, GpuBlockAtlas Atlas, GuiTextureId HotbarTexture);

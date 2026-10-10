using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// The GPU resources derived from the registered block materials, swapped as one on a content reload.
/// </summary>
/// <param name="Layers">Resolves block face UVs in the texture arrays for chunk meshing.</param>
/// <param name="Textures">The texture arrays terrain shading samples.</param>
/// <param name="Icons">The albedo of each material as a GUI texture for the hotbar.</param>
public sealed record RhiBlockContent(BlockTextureLayers Layers, GpuBlockTextures Textures, IReadOnlyDictionary<ResourceLocation, GuiTextureId> Icons);

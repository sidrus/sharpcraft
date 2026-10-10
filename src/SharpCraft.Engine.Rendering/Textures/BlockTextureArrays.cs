using SharpCraft.Sdk.Resources;

namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// The mipmapped albedo, LabPBR normal, and LabPBR specular arrays of every block material, one layer per material.
/// </summary>
/// <param name="Albedo">The sRGB albedo array.</param>
/// <param name="Normal">The LabPBR <c>_n</c> array.</param>
/// <param name="Specular">The LabPBR <c>_s</c> array.</param>
/// <param name="Layers">The layer of each material, shared by all three arrays.</param>
public sealed record BlockTextureArrays(
    TextureArrayData Albedo,
    TextureArrayData Normal,
    TextureArrayData Specular,
    IReadOnlyDictionary<ResourceLocation, int> Layers);

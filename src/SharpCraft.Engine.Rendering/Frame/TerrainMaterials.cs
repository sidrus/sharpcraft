using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The sampled views of the block atlas layers that terrain shading reads.
/// </summary>
/// <param name="Albedo">The sRGB albedo layer.</param>
/// <param name="Normal">The tangent-space normal layer.</param>
/// <param name="AmbientOcclusion">The ambient occlusion layer.</param>
/// <param name="Metallic">The metallic layer.</param>
/// <param name="Roughness">The roughness layer.</param>
public sealed record TerrainMaterials(
    BindlessIndex Albedo,
    BindlessIndex Normal,
    BindlessIndex AmbientOcclusion,
    BindlessIndex Metallic,
    BindlessIndex Roughness);

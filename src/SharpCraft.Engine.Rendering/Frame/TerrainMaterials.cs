using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The sampled views of the block texture arrays that terrain shading reads.
/// </summary>
/// <param name="Albedo">The sRGB albedo array.</param>
/// <param name="Normal">The LabPBR normal array.</param>
/// <param name="Specular">The LabPBR specular array.</param>
public sealed record TerrainMaterials(BindlessIndex Albedo, BindlessIndex Normal, BindlessIndex Specular);

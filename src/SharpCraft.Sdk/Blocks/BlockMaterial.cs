namespace SharpCraft.Sdk.Blocks;

/// <summary>
/// A LabPBR 1.3 texture set for a block face. Every file is a square power-of-two PNG of one shared size.
/// </summary>
/// <param name="AlbedoPath">Absolute path of the sRGB albedo PNG.</param>
/// <param name="NormalPath">Absolute path of the LabPBR <c>_n</c> PNG, which holds the DirectX-convention normal XY, ambient occlusion, and height.</param>
/// <param name="SpecularPath">Absolute path of the LabPBR <c>_s</c> PNG, which holds the smoothness, the F0 or metal code, the porosity, and the emission.</param>
public sealed record BlockMaterial(string AlbedoPath, string? NormalPath = null, string? SpecularPath = null);

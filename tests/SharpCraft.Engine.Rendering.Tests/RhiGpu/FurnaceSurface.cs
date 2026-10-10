namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The gray surface a furnace test shades.
/// </summary>
/// <param name="Albedo">The albedo of every channel.</param>
/// <param name="Metallic">The metalness.</param>
/// <param name="Roughness">The perceptual roughness.</param>
public sealed record FurnaceSurface(float Albedo, float Metallic, float Roughness);

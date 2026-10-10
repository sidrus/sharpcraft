using System.Numerics;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// An isotropic point light authored in photometric units.
/// </summary>
/// <param name="Position">The light's world position.</param>
/// <param name="Color">The light's linear color.</param>
/// <param name="LuminousFlux">The total light emitted, in lumens.</param>
/// <param name="Range">The distance in meters where the falloff reaches 0 and the cluster cull sphere ends.</param>
public record struct PointLightData(Vector3 Position, Vector3 Color, float LuminousFlux, float Range);

using System.Numerics;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>A directional light as the render pipeline consumes it, in lux.</summary>
public record struct DirectionalLightData(
    Vector3 Direction,
    Vector3 Color,
    float IlluminanceLux = 0.0f
);

using System.Numerics;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// A point light's range as a sphere in view space.
/// </summary>
/// <param name="Center">The light's view-space position.</param>
/// <param name="Radius">The light's range.</param>
public readonly record struct ViewSpaceSphere(Vector3 Center, float Radius);

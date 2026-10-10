using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// A square grid of ground points that <c>ShadowSample.hlsl</c> evaluates against one cascade.
/// </summary>
/// <param name="Center">The grid's center on the ground.</param>
/// <param name="Cascade">The cascade layer the points are shadowed from.</param>
/// <param name="GridCount">The points along each side.</param>
/// <param name="GridSpacing">The meters between neighboring points.</param>
public sealed record GroundPatch(Vector3 Center, int Cascade, int GridCount, float GridSpacing);

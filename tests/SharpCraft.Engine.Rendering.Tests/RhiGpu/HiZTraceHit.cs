using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The <c>HiZHit</c> that <c>HiZTraceProbe.hlsl</c> stores.
/// </summary>
/// <param name="Uv">The top-left screen uv of the hit.</param>
/// <param name="Depth">The mip 0 depth at the hit.</param>
/// <param name="Found">1 for a hit and 0 for a miss.</param>
public readonly record struct HiZTraceHit(Vector2 Uv, float Depth, int Found);

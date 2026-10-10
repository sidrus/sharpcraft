using System.Numerics;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// The view-space axis-aligned bounding box of one light cluster.
/// </summary>
/// <param name="Min">The minimum corner.</param>
/// <param name="Max">The maximum corner.</param>
public readonly record struct ClusterBounds(Vector3 Min, Vector3 Max);

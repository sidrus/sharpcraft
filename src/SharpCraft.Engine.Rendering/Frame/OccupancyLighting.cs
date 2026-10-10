using System.Numerics;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The occupancy clipmap the shading passes trace for sky visibility.
/// </summary>
/// <param name="View">The clipmap buffer's raw shader-resource view.</param>
/// <param name="Levels">One float4(origin, top) per level, the minimum corner in world blocks and the world Y above which the level holds nothing.</param>
public sealed record OccupancyLighting(BindlessIndex View, IReadOnlyList<Vector4> Levels);

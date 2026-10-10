using System.Numerics;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// What the light cluster cull reads for one frame.
/// </summary>
/// <param name="View">Transforms a world position into view space.</param>
/// <param name="Projection">The camera's symmetric perspective projection.</param>
/// <param name="Lights">The frame's point lights, of which the first <see cref="ClusterGrid.MaxLights"/> are culled.</param>
public sealed record LightClusterFrame(Matrix4x4 View, Matrix4x4 Projection, IReadOnlyList<PointLightData> Lights);

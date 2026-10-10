using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// What shading passes read to loop over a cluster's lights.
/// </summary>
/// <param name="Lights">The raw view over the upload ring that holds the frame's light list.</param>
/// <param name="LightsByteOffset">The byte offset of the first light in <paramref name="Lights"/>.</param>
/// <param name="Counts">The raw view over one light count per cluster.</param>
/// <param name="Indices">The raw view over each cluster's slot of light indices.</param>
/// <param name="CountsBuffer">The graph reference of the count buffer.</param>
/// <param name="IndicesBuffer">The graph reference of the index buffer.</param>
public readonly record struct ClusterLightViews(
    BindlessIndex Lights,
    int LightsByteOffset,
    BindlessIndex Counts,
    BindlessIndex Indices,
    BufferRef CountsBuffer,
    BufferRef IndicesBuffer);

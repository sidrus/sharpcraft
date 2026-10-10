using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Meshes;

/// <summary>
/// The GPU resources of an uploaded static mesh.
/// </summary>
/// <param name="Vertices">The vertex buffer.</param>
/// <param name="VertexView">The heap index of the raw view over the vertex buffer.</param>
/// <param name="VertexCount">The number of vertices.</param>
/// <param name="Texture">The base color texture and its sampled view.</param>
internal readonly record struct StaticMeshResources(BufferHandle Vertices, BindlessIndex VertexView, int VertexCount, UploadedTexture Texture);

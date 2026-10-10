using System.Numerics;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Chunks;

/// <summary>
/// A chunk's opaque or water mesh in GPU buffers.
/// </summary>
/// <param name="Vertices">The device-local vertex buffer of 32-byte pos(3)/uv(2)/normal(3) vertices.</param>
/// <param name="VertexView">The raw (<c>ByteAddressBuffer</c>) view of <paramref name="Vertices"/>.</param>
/// <param name="Indices">The device-local index buffer, read as <see cref="IndexFormat.UInt32"/>.</param>
/// <param name="IndexCount">The number of indices.</param>
/// <param name="Origin">The chunk's world position.</param>
public sealed record GpuChunkMesh(BufferHandle Vertices, BindlessIndex VertexView, BufferHandle Indices, int IndexCount, Vector3 Origin);

using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The graph references of one chunk mesh's buffers that the frame's upload pass writes.
/// </summary>
/// <param name="Vertices">The vertex buffer.</param>
/// <param name="Indices">The index buffer.</param>
public sealed record ChunkUploadBuffers(BufferRef Vertices, BufferRef Indices);

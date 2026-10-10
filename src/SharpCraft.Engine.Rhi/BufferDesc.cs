namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes a buffer.
/// </summary>
/// <param name="Size">The size in bytes.</param>
/// <param name="Stride">The element size in bytes for structured views.</param>
/// <param name="Usage">The ways the buffer is used.</param>
/// <param name="Memory">The memory the buffer lives in.</param>
public sealed record BufferDesc(long Size, int Stride, BufferUsage Usage, MemoryKind Memory);

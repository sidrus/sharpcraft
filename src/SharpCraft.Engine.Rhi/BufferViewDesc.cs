namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes a shader view of a byte range of a buffer.
/// </summary>
/// <param name="Kind">How shaders address the view.</param>
/// <param name="Offset">The first byte in the view.</param>
/// <param name="Size">The number of bytes in the view.</param>
public sealed record BufferViewDesc(BufferViewKind Kind, long Offset, long Size);

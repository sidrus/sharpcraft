namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A CPU-writable slice of the current frame's upload ring.
/// </summary>
/// <param name="Buffer">The upload ring buffer.</param>
/// <param name="Offset">The slice's byte offset in the ring.</param>
/// <param name="Size">The slice's size in bytes.</param>
/// <param name="RawView">A <c>ByteAddressBuffer</c> view of the whole ring, so shaders read the slice at <paramref name="Offset"/>.</param>
/// <param name="CpuAddress">The mapped address of the slice.</param>
public readonly record struct UploadAllocation(BufferHandle Buffer, long Offset, int Size, BindlessIndex RawView, nint CpuAddress)
{
    /// <summary>
    /// The slice's mapped bytes.
    /// </summary>
    public unsafe Span<byte> Span => new((void*)CpuAddress, Size);
}

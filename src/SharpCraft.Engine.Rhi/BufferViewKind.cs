namespace SharpCraft.Engine.Rhi;

/// <summary>
/// How shaders address a buffer view.
/// </summary>
public enum BufferViewKind
{
    /// <summary>
    /// A <c>StructuredBuffer</c> with the buffer's stride.
    /// </summary>
    Structured,

    /// <summary>
    /// A <c>ByteAddressBuffer</c>.
    /// </summary>
    Raw
}

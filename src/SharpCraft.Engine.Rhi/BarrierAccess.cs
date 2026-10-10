namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The memory accesses a barrier makes available or visible.
/// </summary>
[Flags]
public enum BarrierAccess
{
    /// <summary>
    /// No access.
    /// </summary>
    NoAccess = 0,

    /// <summary>
    /// Constant buffer reads.
    /// </summary>
    ConstantBuffer = 1,

    /// <summary>
    /// Index buffer reads.
    /// </summary>
    IndexBuffer = 2,

    /// <summary>
    /// Shader reads of sampled textures and buffers.
    /// </summary>
    ShaderResource = 4,

    /// <summary>
    /// Shader storage reads and writes.
    /// </summary>
    UnorderedAccess = 8,

    /// <summary>
    /// Color attachment reads and writes.
    /// </summary>
    RenderTarget = 16,

    /// <summary>
    /// Depth attachment reads.
    /// </summary>
    DepthStencilRead = 32,

    /// <summary>
    /// Depth attachment reads and writes.
    /// </summary>
    DepthStencilWrite = 64,

    /// <summary>
    /// Copy command reads.
    /// </summary>
    CopySource = 128,

    /// <summary>
    /// Copy command writes.
    /// </summary>
    CopyDest = 256,

    /// <summary>
    /// Indirect argument reads.
    /// </summary>
    IndirectArgument = 512
}

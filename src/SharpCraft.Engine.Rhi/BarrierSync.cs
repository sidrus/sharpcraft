namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The pipeline stages a barrier waits on or blocks.
/// </summary>
[Flags]
public enum BarrierSync
{
    /// <summary>
    /// No stage.
    /// </summary>
    None = 0,

    /// <summary>
    /// Index buffer reads.
    /// </summary>
    IndexInput = 1,

    /// <summary>
    /// Vertex shader execution.
    /// </summary>
    VertexShading = 2,

    /// <summary>
    /// Pixel shader execution.
    /// </summary>
    PixelShading = 4,

    /// <summary>
    /// Depth testing and writes.
    /// </summary>
    DepthStencil = 8,

    /// <summary>
    /// Color attachment output.
    /// </summary>
    RenderTarget = 16,

    /// <summary>
    /// Compute shader execution.
    /// </summary>
    ComputeShading = 32,

    /// <summary>
    /// Copy commands.
    /// </summary>
    Copy = 64,

    /// <summary>
    /// Indirect argument reads.
    /// </summary>
    ExecuteIndirect = 128,

    /// <summary>
    /// Every stage.
    /// </summary>
    All = 256
}

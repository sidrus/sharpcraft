namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The pipeline stage a shader entry point runs in.
/// </summary>
public enum ShaderStage
{
    /// <summary>
    /// A vertex shader.
    /// </summary>
    Vertex,

    /// <summary>
    /// A pixel shader.
    /// </summary>
    Pixel,

    /// <summary>
    /// A compute shader.
    /// </summary>
    Compute
}

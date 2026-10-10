namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The ways a buffer may be used.
/// </summary>
[Flags]
public enum BufferUsage
{
    /// <summary>
    /// No usage.
    /// </summary>
    None = 0,

    /// <summary>
    /// Read in shaders as a structured or raw buffer.
    /// </summary>
    ShaderResource = 1,

    /// <summary>
    /// Written in shaders as a structured or raw buffer.
    /// </summary>
    UnorderedAccess = 2,

    /// <summary>
    /// Bound as an index buffer.
    /// </summary>
    Index = 4,

    /// <summary>
    /// Read by copy commands.
    /// </summary>
    CopySource = 8,

    /// <summary>
    /// Written by copy commands.
    /// </summary>
    CopyDest = 16
}

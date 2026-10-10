namespace SharpCraft.Engine.Rhi;

/// <summary>
/// What happens to an attachment's contents when rendering begins.
/// </summary>
public enum LoadOp
{
    /// <summary>
    /// Keep the existing contents.
    /// </summary>
    Load,

    /// <summary>
    /// Clear to the attachment's clear value.
    /// </summary>
    Clear,

    /// <summary>
    /// The existing contents are undefined.
    /// </summary>
    DontCare
}

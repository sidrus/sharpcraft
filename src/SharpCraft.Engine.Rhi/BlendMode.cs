namespace SharpCraft.Engine.Rhi;

/// <summary>
/// How a pipeline combines its output with the color attachment.
/// </summary>
public enum BlendMode
{
    /// <summary>
    /// Overwrite the attachment.
    /// </summary>
    Opaque,

    /// <summary>
    /// Straight alpha blending over the attachment.
    /// </summary>
    AlphaBlend
}

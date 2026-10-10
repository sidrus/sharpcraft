namespace SharpCraft.Engine.Rhi;

/// <summary>
/// What happens to an attachment's contents when rendering ends.
/// </summary>
public enum StoreOp
{
    /// <summary>
    /// Keep the rendered contents.
    /// </summary>
    Store,

    /// <summary>
    /// The rendered contents may be discarded.
    /// </summary>
    DontCare
}

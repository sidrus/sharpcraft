namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The reversed-Z depth comparisons, where a greater depth is nearer the camera.
/// </summary>
public enum DepthCompare
{
    /// <summary>
    /// Pass when the incoming depth is greater than the stored depth.
    /// </summary>
    Greater,

    /// <summary>
    /// Pass when the incoming depth is greater than or equal to the stored depth.
    /// </summary>
    GreaterEqual
}

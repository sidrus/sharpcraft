namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Which triangles the rasterizer discards.
/// </summary>
public enum CullMode
{
    /// <summary>
    /// Draw every triangle.
    /// </summary>
    None,

    /// <summary>
    /// Discard counterclockwise triangles, which face away from the camera.
    /// </summary>
    Back
}

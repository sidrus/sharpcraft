namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The kind of adapter a device is created on.
/// </summary>
public enum GpuAdapterKind
{
    /// <summary>
    /// A physical GPU.
    /// </summary>
    Hardware,

    /// <summary>
    /// A CPU rasterizer: WARP on Direct3D 12, lavapipe on Vulkan.
    /// </summary>
    Software
}

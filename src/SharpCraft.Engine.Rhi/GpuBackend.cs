namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The native graphics API behind an RHI device.
/// </summary>
public enum GpuBackend
{
    /// <summary>
    /// Direct3D 12 through the Agility SDK.
    /// </summary>
    D3D12,

    /// <summary>
    /// Vulkan 1.3.
    /// </summary>
    Vulkan
}

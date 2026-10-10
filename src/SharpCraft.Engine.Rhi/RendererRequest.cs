namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The RHI backend the player asked for on the command line.
/// </summary>
public enum RendererRequest
{
    /// <summary>
    /// Direct3D 12 only.
    /// </summary>
    D3D12,

    /// <summary>
    /// Vulkan only.
    /// </summary>
    Vulkan
}

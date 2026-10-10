namespace SharpCraft.Client;

/// <summary>
/// The game renderer selected on the command line.
/// </summary>
public enum RendererChoice
{
    /// <summary>
    /// The platform's preferred RHI backend with fallback.
    /// </summary>
    Auto,

    /// <summary>
    /// The RHI renderer on Direct3D 12.
    /// </summary>
    D3D12,

    /// <summary>
    /// The RHI renderer on Vulkan.
    /// </summary>
    Vulkan
}

namespace SharpCraft.Client;

/// <summary>
/// The game renderer selected on the command line.
/// </summary>
public enum RendererChoice
{
    /// <summary>
    /// The OpenGL 4.6 renderer.
    /// </summary>
    LegacyGl,

    /// <summary>
    /// The RHI renderer on Direct3D 12.
    /// </summary>
    D3D12,

    /// <summary>
    /// The RHI renderer on Vulkan.
    /// </summary>
    Vulkan
}

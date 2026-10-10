namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The bytecode format a shader compiles to.
/// </summary>
public enum ShaderTarget
{
    /// <summary>
    /// DXIL for Direct3D 12.
    /// </summary>
    Dxil,

    /// <summary>
    /// SPIR-V for Vulkan.
    /// </summary>
    Spirv
}

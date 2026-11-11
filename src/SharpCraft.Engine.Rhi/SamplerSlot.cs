namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The fixed entries of the sampler heap, mirrored by <c>Samplers.hlsli</c>.
/// </summary>
public enum SamplerSlot
{
    /// <summary>
    /// Point minification, magnification, and mip filtering with clamp addressing.
    /// </summary>
    PointClamp = 0,

    /// <summary>
    /// Linear minification and magnification, point mip filtering, clamp addressing.
    /// </summary>
    LinearClamp = 1,

    /// <summary>
    /// Linear minification and magnification, point mip filtering, wrap addressing.
    /// </summary>
    LinearWrap = 2,

    /// <summary>
    /// 16x anisotropic filtering with linear minification, magnification, and mip filtering, wrap addressing.
    /// </summary>
    AnisotropicWrap = 3,

    /// <summary>
    /// Linear comparison filtering with <c>GREATER</c> for reversed-Z shadows, clamp addressing.
    /// </summary>
    ShadowCompare = 4,

    /// <summary>
    /// Linear minification, magnification, and mip filtering with clamp addressing.
    /// </summary>
    TrilinearClamp = 5,

    /// <summary>
    /// 16x anisotropic filtering with linear minification, magnification, and mip filtering, wrap addressing on u and clamp
    /// addressing on v.
    /// </summary>
    AnisotropicWrapClampV = 6
}

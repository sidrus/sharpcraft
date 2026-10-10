namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A texel format.
/// </summary>
public enum Format
{
    /// <summary>
    /// No format.
    /// </summary>
    Unknown,

    /// <summary>
    /// Four 8-bit unsigned normalized channels.
    /// </summary>
    Rgba8Unorm,

    /// <summary>
    /// Four 8-bit unsigned normalized channels with sRGB decoding on read.
    /// </summary>
    Rgba8UnormSrgb,

    /// <summary>
    /// Four 8-bit unsigned normalized channels in blue, green, red, alpha order.
    /// </summary>
    Bgra8Unorm,

    /// <summary>
    /// Four 16-bit float channels.
    /// </summary>
    Rgba16Float,

    /// <summary>
    /// One 16-bit float channel.
    /// </summary>
    R16Float,

    /// <summary>
    /// Two 16-bit float channels.
    /// </summary>
    Rg16Float,

    /// <summary>
    /// One 32-bit float channel.
    /// </summary>
    R32Float,

    /// <summary>
    /// Four 32-bit float channels.
    /// </summary>
    Rgba32Float,

    /// <summary>
    /// One 32-bit float depth channel, sampled through the comparison sampler.
    /// </summary>
    D32Float
}

using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/ExposureHistogram.hlsl</c>, mirroring <c>Shared/ExposureHistogramConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ExposureHistogramConstants
{
    /// <summary>
    /// The heap index of the scene color's sampled view.
    /// </summary>
    public uint SceneIndex;

    /// <summary>
    /// The heap index of the writable raw view over the 256 histogram bins.
    /// </summary>
    public uint HistogramIndex;

    /// <summary>
    /// The log2 of the darkest pre-exposed luminance the histogram bins.
    /// </summary>
    public float MinLogLuminance;

    /// <summary>
    /// The reciprocal of the histogram's log2 luminance range.
    /// </summary>
    public float InverseLogLuminanceRange;

    /// <summary>
    /// The scene color's width in texels.
    /// </summary>
    public uint Width;

    /// <summary>
    /// The scene color's height in texels.
    /// </summary>
    public uint Height;
}

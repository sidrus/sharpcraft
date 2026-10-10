using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/ExposureAverage.hlsl</c>, mirroring <c>Shared/ExposureAverageConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ExposureAverageConstants
{
    /// <summary>
    /// The heap index of the writable raw view over the 256 histogram bins.
    /// </summary>
    public uint HistogramIndex;

    /// <summary>
    /// The heap index of the writable raw view over the adapted absolute exposure.
    /// </summary>
    public uint ExposureIndex;

    /// <summary>
    /// The log2 of the darkest pre-exposed luminance the histogram bins.
    /// </summary>
    public float MinLogLuminance;

    /// <summary>
    /// The histogram's log2 luminance range.
    /// </summary>
    public float LogLuminanceRange;

    /// <summary>
    /// The fraction of the way the exposure moves toward its target this frame.
    /// </summary>
    public float TimeCoefficient;

    /// <summary>
    /// The reciprocal of the shading-time pre-exposure.
    /// </summary>
    public float InversePreExposure;

    /// <summary>
    /// The brightest exposure permitted, as EV100.
    /// </summary>
    public float MinEv100;

    /// <summary>
    /// The darkest exposure permitted, as EV100.
    /// </summary>
    public float MaxEv100;

    /// <summary>
    /// The fraction of the total histogram weight, counted from the darkest bin, below which weight is left out of the average.
    /// </summary>
    public float LowPercentile;

    /// <summary>
    /// The fraction of the total histogram weight, counted from the darkest bin, above which weight is left out of the average.
    /// </summary>
    public float HighPercentile;
}

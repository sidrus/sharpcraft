using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/BloomDown.hlsl</c>, mirroring <c>Shared/BloomDownConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct BloomDownConstants
{
    /// <summary>
    /// The heap index of the texture downsampled, the scene for level 0 and the previous level otherwise.
    /// </summary>
    public uint SourceIndex;

    /// <summary>
    /// Nonzero for level 0, which applies the Karis average and the soft-knee prefilter.
    /// </summary>
    public uint FirstPass;

    /// <summary>
    /// The soft-knee threshold of the prefilter.
    /// </summary>
    public float Threshold;

    /// <summary>
    /// The largest value per channel the prefilter lets through.
    /// </summary>
    public float MaxLuminance;

    /// <summary>
    /// The reciprocal of the source size in texels.
    /// </summary>
    public Vector2 SourceTexelSize;
}

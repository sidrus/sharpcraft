using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/BloomUp.hlsl</c>, mirroring <c>Shared/BloomUpConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct BloomUpConstants
{
    /// <summary>
    /// The reciprocal of the smaller level's size in texels.
    /// </summary>
    public Vector2 SourceTexelSize;

    /// <summary>
    /// The heap index of the smaller level the tent filter upsamples.
    /// </summary>
    public uint SourceIndex;

    /// <summary>
    /// The heap index of the downsampled destination level.
    /// </summary>
    public uint BaseIndex;

    /// <summary>
    /// How far the result lerps from the destination level toward the tent of the smaller level.
    /// </summary>
    public float Weight;
}

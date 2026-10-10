using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/VolumetricMarch.hlsl</c>, mirroring <c>Shared/VolumetricMarchConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct VolumetricMarchConstants
{
    /// <summary>
    /// The heap index of the full-resolution scene depth.
    /// </summary>
    public uint DepthIndex;

    /// <summary>
    /// The number of march steps along each view ray, at least 1.
    /// </summary>
    public uint Steps;

    /// <summary>
    /// The per-frame offset in [0, 1) added to the dithered march start.
    /// </summary>
    public float FrameJitter;

    /// <summary>
    /// The scattering and extinction coefficient at the fog floor, per meter.
    /// </summary>
    public float Density;

    /// <summary>
    /// The extra extinction of haze that attenuates without scattering, per meter.
    /// </summary>
    public float Extinction;

    /// <summary>
    /// Scales the in-scatter and fades the extinction toward none.
    /// </summary>
    public float Intensity;

    /// <summary>
    /// The Henyey-Greenstein asymmetry of the sun's scattering.
    /// </summary>
    public float MieG;

    /// <summary>
    /// The march length in meters of a ray that hits no opaque surface, and the longest march.
    /// </summary>
    public float MaxDistance;

    /// <summary>
    /// The ambient fog color scattered where the sun is shadowed.
    /// </summary>
    public Vector3 FogColor;
}

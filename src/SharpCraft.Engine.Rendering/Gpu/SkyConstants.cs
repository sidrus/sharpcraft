using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/Sky.hlsl</c>, mirroring <c>Shared/SkyConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SkyConstants
{
    /// <summary>
    /// The direction moonlight travels.
    /// </summary>
    public Vector3 MoonDirection;

    /// <summary>
    /// The moon disk's pre-exposed luminance.
    /// </summary>
    public float MoonLuminance;

    /// <summary>
    /// The moon's linear color.
    /// </summary>
    public Vector3 MoonColor;

    /// <summary>
    /// The pre-exposed luminance of the night sky and the scale of the stars.
    /// </summary>
    public float NightSkyLuminance;

    /// <summary>
    /// The extraterrestrial illuminance in lux times the pre-exposure, or 0 without a sun.
    /// </summary>
    public float SunIlluminance;

    /// <summary>
    /// The Mie phase anisotropy.
    /// </summary>
    public float MieG;

    /// <summary>
    /// The number of ray-march steps along each view ray.
    /// </summary>
    public uint Samples;
}

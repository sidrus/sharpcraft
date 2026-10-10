using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/Sun.hlsl</c>, mirroring <c>Shared/SunConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SunConstants
{
    /// <summary>
    /// The normalized direction from the camera to the sun.
    /// </summary>
    public Vector3 ToSun;

    /// <summary>
    /// The disk's pre-exposed luminance.
    /// </summary>
    public float Luminance;

    /// <summary>
    /// The sun's linear color.
    /// </summary>
    public Vector3 Color;

    /// <summary>
    /// The sine of the sun's elevation.
    /// </summary>
    public float Elevation;

    /// <summary>
    /// The disk's opacity, 0 below the horizon and 1 once risen.
    /// </summary>
    public float ElevationFade;

    /// <summary>
    /// The billboard's half extent in world units at the billboard distance.
    /// </summary>
    public float Size;
}

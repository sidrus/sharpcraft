using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// One point light in the frame's light list, mirroring <c>Shared/PointLight.hlsli</c>. Lights are packed at a 44-byte stride.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct PointLight
{
    /// <summary>
    /// The light's world position.
    /// </summary>
    public Vector3 Position;

    /// <summary>
    /// The distance beyond which the light contributes nothing.
    /// </summary>
    public float Range;

    /// <summary>
    /// The light's linear color.
    /// </summary>
    public Vector3 Color;

    /// <summary>
    /// The scale applied to <see cref="Color"/>.
    /// </summary>
    public float Intensity;

    /// <summary>
    /// The constant, linear, and quadratic attenuation coefficients.
    /// </summary>
    public Vector3 Attenuation;
}

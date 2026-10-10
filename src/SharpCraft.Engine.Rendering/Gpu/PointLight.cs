using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// One point light in the frame's light list, mirroring <c>Shared/PointLight.hlsli</c>. Lights are packed at a 32-byte stride.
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
    /// The luminous intensity in candela, pre-exposed.
    /// </summary>
    public float Intensity;
}

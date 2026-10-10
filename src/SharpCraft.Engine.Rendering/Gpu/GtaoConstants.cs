using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/Gtao.hlsl</c>, mirroring <c>Shared/GtaoConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct GtaoConstants
{
    /// <summary>
    /// The heap index of the prepass depth.
    /// </summary>
    public uint DepthIndex;

    /// <summary>
    /// The sampling radius in meters.
    /// </summary>
    public float Radius;

    /// <summary>
    /// Scales the accumulated occlusion.
    /// </summary>
    public float Intensity;

    /// <summary>
    /// The fraction of a turn added to every pixel's sample rotation this frame.
    /// </summary>
    public float FrameJitter;

    /// <summary>
    /// The projection's <c>M11</c> and <c>M22</c>, which project the radius onto the screen.
    /// </summary>
    public Vector2 ProjectionScale;

    /// <summary>
    /// The size of one texel in screen uv.
    /// </summary>
    public Vector2 TexelSize;

    /// <summary>
    /// The heap index of the prepass normal and roughness.
    /// </summary>
    public uint NormalRoughnessIndex;
}

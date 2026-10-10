using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/ContactShadows.hlsl</c>, mirroring <c>Shared/ContactShadowConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ContactShadowConstants
{
    /// <summary>
    /// The heap index of the scene depth.
    /// </summary>
    public uint DepthIndex;

    /// <summary>
    /// The number of steps the ray takes toward the sun.
    /// </summary>
    public uint StepCount;

    /// <summary>
    /// The length of the ray in meters.
    /// </summary>
    public float RayLength;

    /// <summary>
    /// The largest view distance in meters by which a surface may lie in front of a step and still occlude it.
    /// </summary>
    public float Thickness;

    /// <summary>
    /// The fraction of a step added to every pixel's start offset this frame.
    /// </summary>
    public float FrameJitter;
}

using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/Output.hlsl</c>, mirroring <c>Shared/OutputConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct OutputConstants
{
    /// <summary>
    /// The heap index of the HDR scene texture.
    /// </summary>
    public uint SceneTextureIndex;

    /// <summary>
    /// The exposure multiplied into the scene before tone mapping.
    /// </summary>
    public float Exposure;

    /// <summary>
    /// Nonzero when the camera is under water.
    /// </summary>
    public uint Underwater;

    /// <summary>
    /// Seconds since the renderer started, driving the underwater wobble.
    /// </summary>
    public float Time;

    /// <summary>
    /// The reciprocal of the render target size in pixels.
    /// </summary>
    public Vector2 InverseScreenSize;
}

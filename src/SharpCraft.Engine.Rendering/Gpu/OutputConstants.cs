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
    /// The heap index of the resolved HDR scene texture.
    /// </summary>
    public uint SceneTextureIndex;

    /// <summary>
    /// The exposure compensation divided by the shading-time pre-exposure, multiplied into the adapted absolute exposure.
    /// </summary>
    public float Exposure;

    /// <summary>
    /// Nonzero when the camera is under water.
    /// </summary>
    public uint Underwater;

    /// <summary>
    /// The elapsed time in seconds, driving the underwater wobble.
    /// </summary>
    public float Time;

    /// <summary>
    /// The reciprocal of the render target size in pixels.
    /// </summary>
    public Vector2 InverseScreenSize;

    /// <summary>
    /// The heap index of the raw view over the adapted exposure.
    /// </summary>
    public uint ExposureIndex;

    /// <summary>
    /// The heap index of the bloom pyramid's result, read when <see cref="Flags"/> sets bit 0.
    /// </summary>
    public uint BloomIndex;

    /// <summary>
    /// How far the scene is lerped toward the bloom.
    /// </summary>
    public float BloomStrength;

    /// <summary>
    /// The heap index of the local exposure region level, read when <see cref="Flags"/> sets bit 1.
    /// </summary>
    public uint LocalRegionIndex;

    /// <summary>
    /// The heap index of the local exposure frame level, read when <see cref="Flags"/> sets bit 1.
    /// </summary>
    public uint LocalFrameIndex;

    /// <summary>
    /// How strongly each pixel's exposure moves toward the frame average.
    /// </summary>
    public float LocalStrength;

    /// <summary>
    /// Enables the bloom composite (bit 0), local exposure (bit 1), and bilinear upscaling of the scene (bit 2).
    /// </summary>
    public uint Flags;
}

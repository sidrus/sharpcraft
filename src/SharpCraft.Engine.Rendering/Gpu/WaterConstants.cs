using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/Water.hlsl</c>, mirroring <c>Shared/WaterConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WaterConstants
{
    /// <summary>
    /// The world position of the chunk's origin, added to every vertex position.
    /// </summary>
    public Vector3 ChunkOrigin;

    /// <summary>
    /// The heap index of the raw view over the chunk's water vertices.
    /// </summary>
    public uint VertexBufferIndex;

    /// <summary>
    /// The heap index of the opaque scene color snapshot that the refraction and screen-space reflections sample.
    /// </summary>
    public uint SceneColorIndex;

    /// <summary>
    /// The heap index of the opaque scene depth.
    /// </summary>
    public uint SceneDepthIndex;

    /// <summary>
    /// Scales the tilt of the animated wave normal.
    /// </summary>
    public float NormalStrength;

    /// <summary>
    /// Enables screen-space reflections with bit 0 and aerial perspective with bit 1.
    /// </summary>
    public uint Flags;

    /// <summary>
    /// The heap index of the aerial perspective atlas, read when bit 1 of <see cref="Flags"/> is set.
    /// </summary>
    public uint AerialPerspectiveIndex;

    /// <summary>
    /// The heap index of the Hi-Z pyramid of the opaque depth, read when bit 0 of <see cref="Flags"/> is set.
    /// </summary>
    public uint HiZIndex;

    /// <summary>
    /// The number of mips in the Hi-Z pyramid.
    /// </summary>
    public uint HiZMipCount;
}

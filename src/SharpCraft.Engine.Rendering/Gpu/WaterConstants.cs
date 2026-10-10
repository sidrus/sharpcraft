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
    /// The heap index of the opaque scene color snapshot that screen-space reflections sample.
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
    /// Enables screen-space reflections and the bed depth with bit 0.
    /// </summary>
    public uint Flags;
}

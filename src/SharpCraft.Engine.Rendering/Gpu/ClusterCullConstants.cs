using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The constant buffer of <c>Passes/ClusterCull.hlsl</c> at <c>b1</c>, mirroring <c>Shared/ClusterCullConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ClusterCullConstants
{
    /// <summary>
    /// Transforms a world position into view space.
    /// </summary>
    public Matrix4x4 View;

    /// <summary>
    /// The tangents of the horizontal and vertical half fields of view.
    /// </summary>
    public Vector2 TanHalfFov;

    /// <summary>
    /// The heap index of the raw view over the light list.
    /// </summary>
    public uint LightsIndex;

    /// <summary>
    /// The byte offset of the first light in that view.
    /// </summary>
    public uint LightsByteOffset;

    /// <summary>
    /// The number of lights in the list.
    /// </summary>
    public uint LightCount;

    /// <summary>
    /// The heap index of the writable raw view over the per-cluster light counts.
    /// </summary>
    public uint CountsIndex;

    /// <summary>
    /// The heap index of the writable raw view over the per-cluster light index slots.
    /// </summary>
    public uint IndicesIndex;
}

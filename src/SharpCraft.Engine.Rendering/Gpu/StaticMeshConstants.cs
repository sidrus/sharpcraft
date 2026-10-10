using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/StaticMesh.hlsl</c>, mirroring <c>Shared/StaticMeshConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct StaticMeshConstants
{
    /// <summary>
    /// The world position of the placement, added to every vertex position.
    /// </summary>
    public Vector3 Position;

    /// <summary>
    /// The heap index of the raw view over the mesh's vertices.
    /// </summary>
    public uint VertexBufferIndex;

    /// <summary>
    /// The heap index of the mesh's sampled texture.
    /// </summary>
    public uint TextureIndex;
}

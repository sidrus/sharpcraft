using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/Shadow.hlsl</c>, mirroring <c>Shared/ShadowCasterConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ShadowCasterConstants
{
    /// <summary>
    /// The world position of the chunk's origin, added to every vertex position.
    /// </summary>
    public Vector3 ChunkOrigin;

    /// <summary>
    /// The heap index of the raw view over the chunk's vertices.
    /// </summary>
    public uint VertexBufferIndex;
}

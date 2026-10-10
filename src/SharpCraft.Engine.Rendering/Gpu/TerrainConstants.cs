using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/Terrain.hlsl</c>, mirroring <c>Shared/TerrainConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TerrainConstants
{
    /// <summary>
    /// The world position of the chunk's origin, added to every vertex position.
    /// </summary>
    public Vector3 ChunkOrigin;

    /// <summary>
    /// The heap index of the raw view over the chunk's vertices.
    /// </summary>
    public uint VertexBufferIndex;

    /// <summary>
    /// The heap index of the atlas albedo layer.
    /// </summary>
    public uint AlbedoIndex;

    /// <summary>
    /// The heap index of the atlas normal layer.
    /// </summary>
    public uint NormalIndex;

    /// <summary>
    /// The heap index of the atlas ambient occlusion layer.
    /// </summary>
    public uint AmbientOcclusionIndex;

    /// <summary>
    /// The heap index of the atlas metallic layer.
    /// </summary>
    public uint MetallicIndex;

    /// <summary>
    /// The heap index of the atlas roughness layer.
    /// </summary>
    public uint RoughnessIndex;

    /// <summary>
    /// Enables the normal (bit 0), ambient occlusion (bit 1), metallic (bit 2), and roughness (bit 3) maps, and the screen-space
    /// ambient occlusion (bit 4).
    /// </summary>
    public uint MaterialFlags;

    /// <summary>
    /// Scales the tangent-space normal's XY.
    /// </summary>
    public float NormalStrength;

    /// <summary>
    /// Blends between no occlusion and the ambient occlusion map.
    /// </summary>
    public float AmbientOcclusionStrength;

    /// <summary>
    /// Scales the metallic map.
    /// </summary>
    public float MetallicStrength;

    /// <summary>
    /// Scales the roughness map.
    /// </summary>
    public float RoughnessStrength;

    /// <summary>
    /// The heap index of the screen-space ambient occlusion, which multiplies the ambient term.
    /// </summary>
    public uint ScreenOcclusionIndex;
}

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
    /// The heap index of the block albedo array.
    /// </summary>
    public uint AlbedoIndex;

    /// <summary>
    /// The heap index of the block LabPBR normal array.
    /// </summary>
    public uint NormalIndex;

    /// <summary>
    /// The heap index of the block LabPBR specular array.
    /// </summary>
    public uint SpecularIndex;

    /// <summary>
    /// Enables the normal map (bit 0), the normal map's ambient occlusion (bit 1), the specular map (bit 2), parallax occlusion
    /// (bit 3), the screen-space ambient occlusion (bit 4), and the contact shadows (bit 5).
    /// </summary>
    public uint MaterialFlags;

    /// <summary>
    /// Scales the decoded normal's XY.
    /// </summary>
    public float NormalStrength;

    /// <summary>
    /// Blends between no occlusion and the normal map's ambient occlusion.
    /// </summary>
    public float AmbientOcclusionStrength;

    /// <summary>
    /// The parallax depth in blocks at a LabPBR height of 0.
    /// </summary>
    public float ParallaxDepth;

    /// <summary>
    /// The heap index of the screen-space ambient occlusion, which multiplies the ambient term.
    /// </summary>
    public uint ScreenOcclusionIndex;

    /// <summary>
    /// The heap index of the contact shadows' sun visibility, which multiplies the sun light.
    /// </summary>
    public uint ContactShadowIndex;
}

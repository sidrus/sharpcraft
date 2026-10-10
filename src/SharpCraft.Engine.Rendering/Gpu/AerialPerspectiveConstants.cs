using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>aerial_perspective_ps</c>, mirroring <c>Shared/AerialPerspectiveConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct AerialPerspectiveConstants
{
    /// <summary>
    /// The heap index of the aerial perspective atlas.
    /// </summary>
    public uint AtlasIndex;

    /// <summary>
    /// The heap index of the scene depth.
    /// </summary>
    public uint DepthIndex;
}

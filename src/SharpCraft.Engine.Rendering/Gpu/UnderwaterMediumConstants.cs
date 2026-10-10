using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/UnderwaterMedium.hlsl</c>, mirroring <c>Shared/UnderwaterMediumConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct UnderwaterMediumConstants
{
    /// <summary>
    /// The heap index of the scene color snapshot the medium attenuates.
    /// </summary>
    public uint SnapshotIndex;

    /// <summary>
    /// The heap index of the opaque scene depth.
    /// </summary>
    public uint SceneDepthIndex;

    /// <summary>
    /// The heap index of the water surface distances, read when bit 0 of <see cref="Flags"/> is set.
    /// </summary>
    public uint WaterDistanceIndex;

    /// <summary>
    /// Bit 0 is set when the frame drew water and <see cref="WaterDistanceIndex"/> is valid.
    /// </summary>
    public uint Flags;
}

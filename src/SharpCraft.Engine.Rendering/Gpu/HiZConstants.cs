using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/HiZ.hlsl</c>, mirroring <c>Shared/HiZConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct HiZConstants
{
    /// <summary>
    /// The heap index of the source: the depth's shader resource view for the copy, the previous mip's unordered-access view for a
    /// reduction.
    /// </summary>
    public uint SourceIndex;

    /// <summary>
    /// The heap index of the written mip's unordered-access view.
    /// </summary>
    public uint DestinationIndex;

    /// <summary>
    /// The source's width in texels.
    /// </summary>
    public uint SourceWidth;

    /// <summary>
    /// The source's height in texels.
    /// </summary>
    public uint SourceHeight;

    /// <summary>
    /// The written mip's width in texels.
    /// </summary>
    public uint DestinationWidth;

    /// <summary>
    /// The written mip's height in texels.
    /// </summary>
    public uint DestinationHeight;
}

using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/IblDownsample.hlsl</c>, mirroring <c>Shared/IblDownsampleConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct IblDownsampleConstants
{
    /// <summary>
    /// The heap index of the array view over the previous mip.
    /// </summary>
    public uint SourceIndex;

    /// <summary>
    /// The heap index of the writable array view over the mip being written.
    /// </summary>
    public uint OutputIndex;

    /// <summary>
    /// The face size of the mip being written, in texels.
    /// </summary>
    public uint Size;
}

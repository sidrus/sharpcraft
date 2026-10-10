using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/IblDfg.hlsl</c>, mirroring <c>Shared/IblDfgConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct IblDfgConstants
{
    /// <summary>
    /// The heap index of the writable view over the DFG lookup table.
    /// </summary>
    public uint OutputIndex;

    /// <summary>
    /// The table's width and height in texels.
    /// </summary>
    public uint Size;
}

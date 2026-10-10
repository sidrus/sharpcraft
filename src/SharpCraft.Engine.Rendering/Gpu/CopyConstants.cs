using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/Copy.hlsl</c>, mirroring <c>Shared/CopyConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct CopyConstants
{
    /// <summary>
    /// The heap index of the texture copied texel for texel.
    /// </summary>
    public uint SourceIndex;
}

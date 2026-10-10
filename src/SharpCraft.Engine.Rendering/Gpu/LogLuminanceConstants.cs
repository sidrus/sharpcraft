using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/LogLuminance.hlsl</c>, mirroring <c>Shared/LogLuminanceConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct LogLuminanceConstants
{
    /// <summary>
    /// The heap index of the texture the level is averaged from.
    /// </summary>
    public uint SourceIndex;

    /// <summary>
    /// The reciprocal of the source texture's size in texels.
    /// </summary>
    public Vector2 SourceTexelSize;
}

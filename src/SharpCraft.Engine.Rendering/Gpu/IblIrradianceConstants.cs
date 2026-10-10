using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/IblIrradiance.hlsl</c>, mirroring <c>Shared/IblIrradianceConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct IblIrradianceConstants
{
    /// <summary>
    /// The heap index of the cube view over the environment.
    /// </summary>
    public uint SourceIndex;

    /// <summary>
    /// The heap index of the writable array view over the irradiance cube.
    /// </summary>
    public uint OutputIndex;

    /// <summary>
    /// The irradiance face size in texels.
    /// </summary>
    public uint Size;

    /// <summary>
    /// The environment mip every sample reads.
    /// </summary>
    public float SourceMip;
}

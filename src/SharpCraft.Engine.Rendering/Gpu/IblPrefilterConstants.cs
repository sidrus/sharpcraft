using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/IblPrefilter.hlsl</c>, mirroring <c>Shared/IblPrefilterConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct IblPrefilterConstants
{
    /// <summary>
    /// The heap index of the cube view over the environment.
    /// </summary>
    public uint SourceIndex;

    /// <summary>
    /// The heap index of the writable array view over the prefiltered mip being written.
    /// </summary>
    public uint OutputIndex;

    /// <summary>
    /// The face size of the mip being written, in texels.
    /// </summary>
    public uint Size;

    /// <summary>
    /// The perceptual roughness the mip is filtered for.
    /// </summary>
    public float Roughness;

    /// <summary>
    /// The environment's face size in texels, which sets the source mip of each sample.
    /// </summary>
    public float SourceResolution;
}

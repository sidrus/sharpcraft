using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/VolumetricComposite.hlsl</c>, mirroring <c>Shared/VolumetricCompositeConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct VolumetricCompositeConstants
{
    /// <summary>
    /// The heap index of the half-resolution scatter texture, in-scatter in rgb and transmittance in alpha.
    /// </summary>
    public uint ScatterIndex;

    /// <summary>
    /// The heap index of the full-resolution scene depth.
    /// </summary>
    public uint DepthIndex;

    /// <summary>
    /// The camera's near plane distance, which linearizes the infinite reversed-Z depth as near over depth.
    /// </summary>
    public float Near;
}

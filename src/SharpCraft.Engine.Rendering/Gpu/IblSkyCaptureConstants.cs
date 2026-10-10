using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/IblSkyCapture.hlsl</c>, mirroring <c>Shared/IblSkyCaptureConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct IblSkyCaptureConstants
{
    /// <summary>
    /// The direction toward the sun the sky-view LUT is rendered for.
    /// </summary>
    public Vector3 ToSun;

    /// <summary>
    /// The heap index of the writable array view over the environment cube's first mip.
    /// </summary>
    public uint OutputIndex;

    /// <summary>
    /// The heap index of the frame's sky-view LUT.
    /// </summary>
    public uint SkyViewIndex;

    /// <summary>
    /// The pre-exposed luminance of the moonless night sky.
    /// </summary>
    public float NightSkyLuminance;

    /// <summary>
    /// The face size in texels.
    /// </summary>
    public uint Size;
}

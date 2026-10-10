using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The constant buffer of <c>Passes/TaaResolve.hlsl</c> at <c>b1</c>, mirroring <c>Shared/TaaConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TaaConstants
{
    /// <summary>
    /// The inverse of the camera's current unjittered view-projection, which reconstructs a texel's world position from its depth.
    /// </summary>
    public Matrix4x4 InverseViewProjection;

    /// <summary>
    /// The camera's unjittered view-projection in the frame that wrote the history.
    /// </summary>
    public Matrix4x4 PreviousViewProjection;

    /// <summary>
    /// The heap index of the current frame's scene color.
    /// </summary>
    public uint CurrentIndex;

    /// <summary>
    /// The heap index of the history the resolve reads.
    /// </summary>
    public uint HistoryIndex;

    /// <summary>
    /// The heap index of the current frame's reversed-Z depth.
    /// </summary>
    public uint DepthIndex;

    /// <summary>
    /// 1 when the history holds a resolved frame, and 0 when the resolve passes the current color through.
    /// </summary>
    public uint HistoryValid;

    /// <summary>
    /// The size of one texel in uv units.
    /// </summary>
    public Vector2 TexelSize;

    /// <summary>
    /// The weight of the current frame in the blend.
    /// </summary>
    public float BlendFactor;

    /// <summary>
    /// The factor that rescales the history from the pre-exposure that wrote it to the current frame's.
    /// </summary>
    public float HistoryScale;
}

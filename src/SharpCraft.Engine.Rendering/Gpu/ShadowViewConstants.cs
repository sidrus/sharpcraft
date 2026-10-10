using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The constant buffer of <c>Passes/Shadow.hlsl</c> at <c>b1</c>, one per cascade, mirroring <c>Shared/ShadowViewConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ShadowViewConstants
{
    /// <summary>
    /// Transforms a world position into the cascade's reversed-depth light clip space.
    /// </summary>
    public Matrix4x4 ViewProjection;
}

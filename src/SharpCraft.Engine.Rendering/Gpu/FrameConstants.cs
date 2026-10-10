using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The per-frame constant buffer at <c>b1</c>, mirroring <c>Shared/FrameConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct FrameConstants
{
    /// <summary>
    /// Transforms a world position into clip space.
    /// </summary>
    public Matrix4x4 ViewProjection;

    /// <summary>
    /// Transforms a clip-space position back into world space.
    /// </summary>
    public Matrix4x4 InverseViewProjection;

    /// <summary>
    /// Transforms a world position into view space.
    /// </summary>
    public Matrix4x4 View;

    /// <summary>
    /// The camera's world position.
    /// </summary>
    public Vector3 CameraPosition;

    /// <summary>
    /// The elapsed time in seconds.
    /// </summary>
    public float Time;

    /// <summary>
    /// The normalized direction sunlight travels.
    /// </summary>
    public Vector3 SunDirection;

    /// <summary>
    /// The sun's pre-exposed illuminance in lux.
    /// </summary>
    public float SunIlluminance;

    /// <summary>
    /// The sun's linear color.
    /// </summary>
    public Vector3 SunColor;

    /// <summary>
    /// The scale applied to photometric values before they reach the scene target.
    /// </summary>
    public float PreExposure;

    /// <summary>
    /// The render target size in pixels.
    /// </summary>
    public Vector2 ScreenSize;

    /// <summary>
    /// The reciprocal of <see cref="ScreenSize"/>.
    /// </summary>
    public Vector2 InverseScreenSize;

    /// <summary>
    /// Transforms a world position into cascade 0's reversed-depth shadow clip space.
    /// </summary>
    public Matrix4x4 ShadowMatrix0;

    /// <summary>
    /// Transforms a world position into cascade 1's reversed-depth shadow clip space.
    /// </summary>
    public Matrix4x4 ShadowMatrix1;

    /// <summary>
    /// Transforms a world position into cascade 2's reversed-depth shadow clip space.
    /// </summary>
    public Matrix4x4 ShadowMatrix2;

    /// <summary>
    /// Transforms a world position into cascade 3's reversed-depth shadow clip space.
    /// </summary>
    public Matrix4x4 ShadowMatrix3;

    /// <summary>
    /// The view depth in meters at which each cascade ends.
    /// </summary>
    public Vector4 CascadeSplits;

    /// <summary>
    /// The shadow-map UV each cascade's penumbra widens by per meter between blocker and receiver.
    /// </summary>
    public Vector4 PenumbraScales;

    /// <summary>
    /// The meters each cascade's depth range spans.
    /// </summary>
    public Vector4 DepthRanges;

    /// <summary>
    /// The bindless index of the cascade texture array.
    /// </summary>
    public uint ShadowMapIndex;

    /// <summary>
    /// The number of cascades, or 0 when the frame has no shadow map and receivers are fully lit.
    /// </summary>
    public uint CascadeCount;

    /// <summary>
    /// The size of one shadow-map texel in UV.
    /// </summary>
    public float ShadowMapTexelSize;

    /// <summary>
    /// Bit 0 is set when the IBL maps are valid and enabled.
    /// </summary>
    public uint LightingFlags;

    /// <summary>
    /// The bindless index of the irradiance cube.
    /// </summary>
    public uint IrradianceIndex;

    /// <summary>
    /// The bindless index of the prefiltered specular cube.
    /// </summary>
    public uint PrefilterIndex;

    /// <summary>
    /// The bindless index of the DFG lookup texture.
    /// </summary>
    public uint DfgIndex;

    /// <summary>
    /// The prefiltered cube's last mip level.
    /// </summary>
    public float PrefilterMaxMip;

    /// <summary>
    /// The raw view over the frame's point light list.
    /// </summary>
    public uint ClusterLightsIndex;

    /// <summary>
    /// The byte offset of the first light in the light list.
    /// </summary>
    public uint ClusterLightsByteOffset;

    /// <summary>
    /// The raw view over one light count per cluster.
    /// </summary>
    public uint ClusterCountsIndex;

    /// <summary>
    /// The raw view over each cluster's slot of light indices.
    /// </summary>
    public uint ClusterIndicesIndex;

    /// <summary>
    /// The frame's pre-exposure over the pre-exposure the IBL cubes were baked with, or 0 without IBL.
    /// </summary>
    public float IblExposureScale;

    /// <summary>
    /// The raw view over the occupancy clipmap.
    /// </summary>
    public uint OccupancyIndex;

    /// <summary>
    /// The number of clipmap levels, or 0 when the frame has no clipmap or sky visibility is off.
    /// </summary>
    public uint OccupancyLevelCount;

    /// <summary>
    /// The scene frame counter that seeds the per-pixel ray rotation.
    /// </summary>
    public uint FrameIndex;

    /// <summary>
    /// Clipmap level 0's minimum corner in world blocks and the world Y above which it holds nothing.
    /// </summary>
    public Vector4 OccupancyLevel0;

    /// <summary>
    /// Clipmap level 1's minimum corner in world blocks and the world Y above which it holds nothing.
    /// </summary>
    public Vector4 OccupancyLevel1;

    /// <summary>
    /// Clipmap level 2's minimum corner in world blocks and the world Y above which it holds nothing.
    /// </summary>
    public Vector4 OccupancyLevel2;

    /// <summary>
    /// Transforms a world position into clip space without the temporal jitter.
    /// </summary>
    public Matrix4x4 UnjitteredViewProjection;

    /// <summary>
    /// The previous frame's unjittered view-projection, which reprojects a world position into the previous frame.
    /// </summary>
    public Matrix4x4 PreviousViewProjection;

    /// <summary>
    /// The NDC offset the frame's projection is jittered by.
    /// </summary>
    public Vector2 Jitter;

    /// <summary>
    /// The scale applied to texture sampling gradients.
    /// </summary>
    public float TextureGradientScale;

    /// <summary>
    /// The near plane distance of the reversed-Z infinite projection.
    /// </summary>
    public float Near;
}

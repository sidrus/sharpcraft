using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Writes a frame's <see cref="FrameConstants"/> into the upload ring.
/// </summary>
public static class FrameConstantsUpload
{
    private const int ConstantBufferAlignment = 256;
    private const uint IblFlag = 1;

    /// <summary>
    /// Writes the constants into a constant-buffer-aligned upload allocation.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    public static UploadAllocation Write(IGpuDevice device, in FrameConstants constants)
    {
        var allocation = device.AllocateUpload(Marshal.SizeOf<FrameConstants>(), ConstantBufferAlignment);
        MemoryMarshal.Write(allocation.Span, in constants);
        return allocation;
    }

    /// <summary>
    /// Returns the frame constants for the render context and the frame's lighting.
    /// </summary>
    /// <param name="context">The frame's render context.</param>
    /// <param name="lighting">The frame-wide lighting resources.</param>
    /// <param name="frameCamera">The matrices and jitter the frame's geometry is drawn and reprojected with.</param>
    public static FrameConstants Create(RenderContext context, FrameLighting lighting, FrameCamera frameCamera)
    {
        var camera = context.Camera;
        var sun = context.Lighting.Sun;
        Matrix4x4.Invert(frameCamera.ViewProjection, out var inverseViewProjection);
        var screenSize = new Vector2(camera.ScreenWidth, camera.ScreenHeight);
        var constants = new FrameConstants
        {
            ViewProjection = frameCamera.ViewProjection,
            InverseViewProjection = inverseViewProjection,
            View = camera.View,
            CameraPosition = camera.CameraPosition,
            Time = context.Time,
            SunDirection = context.Lighting.SunDirection,
            SunIlluminance = sun?.IlluminanceLux ?? 0.0f,
            SunColor = sun?.Color ?? Vector3.One,
            PreExposure = context.Lighting.PreExposure,
            ScreenSize = screenSize,
            InverseScreenSize = Vector2.One / screenSize,
            FrameIndex = context.Effects.UseTaa ? (uint)lighting.FrameIndex : 0,
            UnjitteredViewProjection = frameCamera.UnjitteredViewProjection,
            PreviousViewProjection = frameCamera.PreviousViewProjection,
            Jitter = frameCamera.Jitter,
            TextureGradientScale = frameCamera.TextureGradientScale,
            Near = camera.Projection.M43
        };

        if (lighting.Shadows is { } shadows)
        {
            var cascades = shadows.Cascades;
            var matrices = cascades.LightSpaceMatrices;
            constants.ShadowMatrix0 = matrices.ElementAtOrDefault(0);
            constants.ShadowMatrix1 = matrices.ElementAtOrDefault(1);
            constants.ShadowMatrix2 = matrices.ElementAtOrDefault(2);
            constants.ShadowMatrix3 = matrices.ElementAtOrDefault(3);
            constants.CascadeSplits = ToVector4(cascades.SplitDepths);
            constants.PenumbraScales = ToVector4(cascades.PenumbraScales);
            constants.DepthRanges = ToVector4(cascades.DepthRanges);
            constants.ShadowMapIndex = shadows.Map.Value;
            constants.CascadeCount = (uint)matrices.Length;
            constants.ShadowMapTexelSize = 1.0f / ShadowMapSettings.MapSize;
        }

        if (lighting.Ibl is { } ibl && context.Effects.UseIbl)
        {
            constants.LightingFlags = IblFlag;
            constants.IrradianceIndex = ibl.Irradiance.Value;
            constants.PrefilterIndex = ibl.Prefilter.Value;
            constants.DfgIndex = ibl.Dfg.Value;
            constants.PrefilterMaxMip = ibl.PrefilterMipCount - 1;
            constants.IblExposureScale = ibl.BakedPreExposure > 0.0f ? context.Lighting.PreExposure / ibl.BakedPreExposure : 0.0f;
        }

        if (lighting.Clusters is { } clusters)
        {
            constants.ClusterLightsIndex = clusters.Lights.Value;
            constants.ClusterLightsByteOffset = (uint)clusters.LightsByteOffset;
            constants.ClusterCountsIndex = clusters.Counts.Value;
            constants.ClusterIndicesIndex = clusters.Indices.Value;
        }

        if (lighting.Occupancy is { } occupancy && context.Effects.UseSkyVisibility)
        {
            var levels = occupancy.Levels;
            constants.OccupancyIndex = occupancy.View.Value;
            constants.OccupancyLevelCount = (uint)Math.Min(levels.Count, OccupancyClipmapLayout.LevelCount);
            constants.OccupancyLevel0 = levels.ElementAtOrDefault(0);
            constants.OccupancyLevel1 = levels.ElementAtOrDefault(1);
            constants.OccupancyLevel2 = levels.ElementAtOrDefault(2);
        }

        return constants;
    }

    private static Vector4 ToVector4(float[] values) => new(
        values.ElementAtOrDefault(0),
        values.ElementAtOrDefault(1),
        values.ElementAtOrDefault(2),
        values.ElementAtOrDefault(3));
}

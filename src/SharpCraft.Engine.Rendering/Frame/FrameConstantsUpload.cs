using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Writes a frame's <see cref="FrameConstants"/> into the upload ring.
/// </summary>
public static class FrameConstantsUpload
{
    private const int ConstantBufferAlignment = 256;

    private static readonly Vector3 _fallbackSunDirection = -Vector3.UnitY;

    /// <summary>
    /// Allocates a constant-buffer-aligned upload allocation and fills it from the render context.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    public static UploadAllocation Write(IGpuDevice device, RenderContext context)
    {
        var camera = context.Camera;
        var sun = context.Lighting.Sun;
        Matrix4x4.Invert(camera.ViewProjection, out var inverseViewProjection);
        var screenSize = new Vector2(camera.ScreenWidth, camera.ScreenHeight);
        var constants = new FrameConstants
        {
            ViewProjection = camera.ViewProjection,
            InverseViewProjection = inverseViewProjection,
            View = camera.View,
            CameraPosition = camera.CameraPosition,
            Time = context.Time,
            SunDirection = ResolveSunDirection(context),
            SunIlluminance = sun?.IlluminanceLux ?? 0.0f,
            SunColor = sun?.Color ?? Vector3.One,
            PreExposure = context.Lighting.PreExposure,
            ScreenSize = screenSize,
            InverseScreenSize = Vector2.One / screenSize
        };

        var allocation = device.AllocateUpload(Marshal.SizeOf<FrameConstants>(), ConstantBufferAlignment);
        MemoryMarshal.Write(allocation.Span, in constants);
        return allocation;
    }

    /// <summary>
    /// Returns the direction sunlight travels, straight down when the frame has no sun.
    /// </summary>
    internal static Vector3 ResolveSunDirection(RenderContext context) => context.Lighting.Sun?.Direction ?? _fallbackSunDirection;
}

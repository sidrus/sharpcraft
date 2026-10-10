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
    /// Seconds since the renderer started.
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
}

using System.Numerics;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Temporal;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The camera matrices and sub-pixel jitter a frame's passes draw and reproject with.
/// </summary>
/// <param name="ViewProjection">The view-projection the frame's geometry is drawn with, jittered when temporal antialiasing is on.</param>
/// <param name="UnjitteredViewProjection">The camera's view-projection without jitter.</param>
/// <param name="PreviousViewProjection">The previous frame's unjittered view-projection.</param>
/// <param name="Jitter">The NDC offset applied to the projection.</param>
/// <param name="TextureGradientScale">The scale applied to texture sampling gradients.</param>
public readonly record struct FrameCamera(
    Matrix4x4 ViewProjection,
    Matrix4x4 UnjitteredViewProjection,
    Matrix4x4 PreviousViewProjection,
    Vector2 Jitter,
    float TextureGradientScale)
{
    /// <summary>
    /// Returns the frame camera for the camera and frame.
    /// </summary>
    /// <param name="camera">The frame's camera.</param>
    /// <param name="frameIndex">The scene frame counter, which selects the jitter sample.</param>
    /// <param name="useTaa">Whether temporal antialiasing jitters the projection.</param>
    /// <param name="previousViewProjection">The previous frame's unjittered view-projection, or null on the first frame.</param>
    public static FrameCamera Create(CameraData camera, int frameIndex, bool useTaa, Matrix4x4? previousViewProjection)
    {
        var unjittered = camera.ViewProjection;
        var jitter = useTaa ? TemporalJitter.CalculateOffset(frameIndex, camera.ScreenWidth, camera.ScreenHeight) : Vector2.Zero;
        var viewProjection = useTaa ? camera.View * TemporalJitter.Apply(camera.Projection, jitter) : unjittered;
        return new FrameCamera(viewProjection, unjittered, previousViewProjection ?? unjittered, jitter, 1.0f);
    }
}

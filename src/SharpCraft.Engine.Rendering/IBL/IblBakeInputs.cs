using System.Numerics;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;

namespace SharpCraft.Engine.Rendering.IBL;

/// <summary>
/// The values an image-based lighting bake captures the sky with, beside the frame's sky-view LUT.
/// </summary>
/// <param name="ToSun">The normalized direction toward the sun, the same direction the frame's sky-view LUT is rendered for.</param>
/// <param name="NightSkyLuminance">The pre-exposed luminance of the moonless night sky.</param>
/// <param name="PreExposure">The pre-exposure the sky-view LUT and the night sky are scaled by.</param>
public readonly record struct IblBakeInputs(Vector3 ToSun, float NightSkyLuminance, float PreExposure)
{
    /// <summary>
    /// Returns the bake inputs for a frame.
    /// </summary>
    /// <param name="context">The frame's render context.</param>
    /// <returns>The inputs, toward the frame constants' fallback sun when the frame has no sun.</returns>
    public static IblBakeInputs FromContext(RenderContext context)
    {
        var lighting = context.Lighting;
        return new IblBakeInputs(
            Vector3.Normalize(-FrameConstantsUpload.ResolveSunDirection(context)),
            Photometry.NightSkyLuminance * lighting.PreExposure,
            lighting.PreExposure);
    }
}

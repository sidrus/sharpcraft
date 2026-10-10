using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Shadows;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Decides whether a frame casts sun shadows and computes its cascades.
/// </summary>
public static class SunShadowCascades
{
    /// <summary>
    /// Returns the reversed-depth cascades of the frame's camera and sun, or null when the frame has no sun or the sun gives no light.
    /// </summary>
    public static ShadowCascades.Result? Compute(RenderContext context)
    {
        if (context.Lighting.Sun is not { IlluminanceLux: > 0.0f } sun)
        {
            return null;
        }

        return ShadowCascades.ComputeReversedDepth(
            context.Camera.View,
            context.Camera.Projection,
            sun.Direction,
            ShadowMapSettings.ShadowDistance,
            ShadowMapSettings.MapSize,
            ShadowMapSettings.CascadeCount);
    }
}

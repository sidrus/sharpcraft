using System.Numerics;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// Converts ImGui clip rectangles into framebuffer scissor rectangles.
/// </summary>
public static class ClipRectScissor
{
    /// <summary>
    /// Converts one draw command's clip rectangle.
    /// </summary>
    /// <param name="clipRect">The clip rectangle as (left, top, right, bottom) in display coordinates.</param>
    /// <param name="transform">The display-to-framebuffer mapping.</param>
    /// <returns>The scissor clamped to the framebuffer, or a zero-size rectangle when nothing is visible.</returns>
    public static Rectangle Convert(Vector4 clipRect, ImGuiViewportTransform transform)
    {
        var framebuffer = new Vector2(transform.Framebuffer.Width, transform.Framebuffer.Height);
        var min = Vector2.Clamp(
            (new Vector2(clipRect.X, clipRect.Y) - transform.DisplayPosition) * transform.FramebufferScale,
            Vector2.Zero,
            framebuffer);
        var max = Vector2.Clamp(
            (new Vector2(clipRect.Z, clipRect.W) - transform.DisplayPosition) * transform.FramebufferScale,
            Vector2.Zero,
            framebuffer);

        if (max.X <= min.X || max.Y <= min.Y)
        {
            return default;
        }

        var left = (int)min.X;
        var top = (int)min.Y;
        return new Rectangle(left, top, (int)max.X - left, (int)max.Y - top);
    }
}

using System.Numerics;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// Maps ImGui display coordinates onto the framebuffer.
/// </summary>
/// <param name="DisplayPosition">The top-left of the ImGui display, <c>ImDrawData.DisplayPos</c>.</param>
/// <param name="FramebufferScale">The pixels per display unit, <c>ImDrawData.FramebufferScale</c>.</param>
/// <param name="Framebuffer">The size of the render target in pixels.</param>
public readonly record struct ImGuiViewportTransform(Vector2 DisplayPosition, Vector2 FramebufferScale, Extent2D Framebuffer);

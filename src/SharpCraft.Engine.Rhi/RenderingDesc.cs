namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes one dynamic rendering scope.
/// </summary>
/// <param name="Colors">The color attachments.</param>
/// <param name="Area">The pixels rendering may touch.</param>
/// <param name="Depth">The depth attachment, or null for a scope without one.</param>
public sealed record RenderingDesc(IReadOnlyList<ColorAttachment> Colors, Rectangle Area, DepthAttachment? Depth = null);

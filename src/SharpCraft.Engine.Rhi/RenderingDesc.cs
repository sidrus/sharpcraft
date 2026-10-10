namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes one dynamic rendering scope.
/// </summary>
/// <param name="Colors">The color attachments.</param>
/// <param name="Area">The pixels rendering may touch.</param>
public sealed record RenderingDesc(IReadOnlyList<ColorAttachment> Colors, Rectangle Area);

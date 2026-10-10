using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The attachments a graphics pass renders into.
/// </summary>
/// <param name="Colors">The color attachments in declaration order.</param>
/// <param name="Depth">The depth attachment, or null.</param>
/// <param name="Size">The size of the attached mip.</param>
public sealed record PassAttachments(IReadOnlyList<GraphColorAttachment> Colors, GraphDepthAttachment? Depth, Extent2D Size);

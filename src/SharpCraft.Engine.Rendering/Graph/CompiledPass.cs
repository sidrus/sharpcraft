namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A surviving pass with the barriers issued before it.
/// </summary>
/// <param name="Name">The debug name.</param>
/// <param name="Barriers">The barriers issued before the pass.</param>
/// <param name="Attachments">The attachments of a graphics pass, or null for any other pass.</param>
/// <param name="Execute">The lambda that records the pass's commands.</param>
public sealed record CompiledPass(string Name, GraphBarriers Barriers, PassAttachments? Attachments, Action<PassContext> Execute);

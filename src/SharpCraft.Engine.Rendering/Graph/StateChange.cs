namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The result of moving a subresource to a new use.
/// </summary>
/// <param name="Next">The state after the use.</param>
/// <param name="Before">The barrier's before state, or null when the use needs no barrier.</param>
internal readonly record struct StateChange(SubresourceState Next, TextureAccess? Before);

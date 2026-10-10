namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The state a graph leaves an imported texture in when the import has no final state.
/// </summary>
/// <param name="Texture">The texture's index in the graph.</param>
/// <param name="State">The state every subresource ends in.</param>
public readonly record struct TextureEndState(int Texture, TextureAccess State);

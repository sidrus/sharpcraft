namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A buffer declared in a render graph.
/// </summary>
/// <param name="Index">The buffer's index in the graph.</param>
public readonly record struct BufferRef(int Index);

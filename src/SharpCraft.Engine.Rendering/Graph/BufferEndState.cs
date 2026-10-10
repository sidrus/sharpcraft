namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The state a graph leaves an imported buffer in when the import has no final state.
/// </summary>
/// <param name="Buffer">The buffer's index in the graph.</param>
/// <param name="State">The state the buffer ends in.</param>
public readonly record struct BufferEndState(int Buffer, BufferAccess State);

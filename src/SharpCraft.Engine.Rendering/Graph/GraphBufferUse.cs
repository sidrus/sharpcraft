namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A pass's declared use of a buffer.
/// </summary>
/// <param name="Buffer">The buffer.</param>
/// <param name="Access">The state the use needs.</param>
public readonly record struct GraphBufferUse(BufferRef Buffer, BufferAccess Access);

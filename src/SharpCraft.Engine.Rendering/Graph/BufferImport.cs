using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A persistent buffer brought into a render graph.
/// </summary>
/// <param name="Buffer">The buffer.</param>
/// <param name="Initial">The state the buffer is in when the graph starts.</param>
/// <param name="Final">The state the graph leaves the buffer in, or null to keep the state of its last use.</param>
public sealed record BufferImport(BufferHandle Buffer, BufferAccess Initial, BufferAccess? Final);

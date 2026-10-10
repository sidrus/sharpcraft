using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A buffer in a render graph description.
/// </summary>
/// <param name="Name">The debug name.</param>
/// <param name="Desc">The buffer's descriptor.</param>
/// <param name="Import">The import, or null for a transient.</param>
public sealed record GraphBuffer(string Name, BufferDesc Desc, BufferImport? Import);

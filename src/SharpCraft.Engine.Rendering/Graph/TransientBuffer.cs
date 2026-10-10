using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A transient buffer used by the surviving passes.
/// </summary>
/// <param name="Buffer">The buffer's index in the graph.</param>
/// <param name="Name">The debug name.</param>
/// <param name="Desc">The buffer's descriptor.</param>
/// <param name="FirstPass">The compiled index of the first pass that uses it.</param>
/// <param name="LastPass">The compiled index of the last pass that uses it.</param>
public sealed record TransientBuffer(int Buffer, string Name, BufferDesc Desc, int FirstPass, int LastPass);

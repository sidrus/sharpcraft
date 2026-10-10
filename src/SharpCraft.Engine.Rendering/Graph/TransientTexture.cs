using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A transient texture used by the surviving passes.
/// </summary>
/// <param name="Texture">The texture's index in the graph.</param>
/// <param name="Name">The debug name.</param>
/// <param name="Desc">The texture's descriptor.</param>
/// <param name="FirstPass">The compiled index of the first pass that uses it.</param>
/// <param name="LastPass">The compiled index of the last pass that uses it.</param>
public sealed record TransientTexture(int Texture, string Name, TextureDesc Desc, int FirstPass, int LastPass);

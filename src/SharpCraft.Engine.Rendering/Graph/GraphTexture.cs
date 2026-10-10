using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A texture in a render graph description.
/// </summary>
/// <param name="Name">The debug name.</param>
/// <param name="Desc">The texture's descriptor.</param>
/// <param name="Import">The import, or null for a transient.</param>
public sealed record GraphTexture(string Name, TextureDesc Desc, TextureImport? Import);

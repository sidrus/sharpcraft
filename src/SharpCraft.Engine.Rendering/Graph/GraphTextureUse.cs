namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A pass's declared use of a texture.
/// </summary>
/// <param name="Texture">The texture and the mips and layers used.</param>
/// <param name="Access">The state the use needs.</param>
public readonly record struct GraphTextureUse(TextureRef Texture, TextureAccess Access);

namespace SharpCraft.Sdk.Assets;

/// <summary>
/// Thrown when a texture file a material requires does not exist.
/// </summary>
/// <param name="path">The path of the missing texture file.</param>
public sealed class TextureNotFoundException(string path)
    : FileNotFoundException($"Required texture '{path}' was not found.", path);

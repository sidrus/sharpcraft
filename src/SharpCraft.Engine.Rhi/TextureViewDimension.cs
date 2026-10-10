namespace SharpCraft.Engine.Rhi;

/// <summary>
/// How a shader view addresses a texture's layers.
/// </summary>
public enum TextureViewDimension
{
    /// <summary>
    /// One layer as a 2D texture.
    /// </summary>
    Texture2D,

    /// <summary>
    /// A run of layers as a 2D texture array.
    /// </summary>
    Texture2DArray,

    /// <summary>
    /// The six layers of a cube texture as a cube.
    /// </summary>
    Cube
}

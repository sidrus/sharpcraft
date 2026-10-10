namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The shape of a texture's layers.
/// </summary>
public enum TextureDimension
{
    /// <summary>
    /// A 2D texture, or a 2D texture array when it has more than one layer.
    /// </summary>
    Texture2D,

    /// <summary>
    /// A cube of six square layers in face order +X, -X, +Y, -Y, +Z, -Z.
    /// </summary>
    Cube
}

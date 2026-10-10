using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The built Hi-Z pyramid as its readers see it.
/// </summary>
/// <param name="Texture">The imported pyramid, which a reader declares with <c>ReadTexture</c> and loads through its whole-texture view.</param>
/// <param name="MipCount">The number of mips.</param>
/// <param name="Size">The size of mip 0.</param>
public sealed record HiZLevels(TextureRef Texture, int MipCount, Extent2D Size);

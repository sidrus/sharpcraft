using System.Numerics;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.ScreenSpace;

/// <summary>
/// The size rules of the Hi-Z depth pyramid.
/// </summary>
public static class HiZPyramid
{
    /// <summary>
    /// Returns the length of the full mip chain of a texture of the size, down to one texel on its longer axis.
    /// </summary>
    /// <param name="size">The size of mip 0.</param>
    public static int CalculateMipCount(Extent2D size) => BitOperations.Log2((uint)Math.Max(size.Width, size.Height)) + 1;
}

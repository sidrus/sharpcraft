namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>LoadArrayTexel.hlsl</c>.
/// </summary>
/// <param name="SourceIndex">The array view's heap index.</param>
/// <param name="OutputIndex">The storage buffer's heap index.</param>
/// <param name="Layer">The layer to read.</param>
/// <param name="Mip">The mip to read.</param>
/// <param name="Size">The width and height of that mip in texels.</param>
/// <param name="FirstTexel">The storage buffer element the mip's first texel goes to.</param>
public readonly record struct LoadArrayTexelConstants(uint SourceIndex, uint OutputIndex, uint Layer, uint Mip, uint Size, uint FirstTexel);

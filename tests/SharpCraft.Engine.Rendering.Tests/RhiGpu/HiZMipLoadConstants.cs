using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>HiZMipLoad.hlsl</c>, which copies one mip of the pyramid's whole-texture view into a storage texture.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct HiZMipLoadConstants(uint SourceIndex, uint OutputIndex, uint Mip, uint Width, uint Height);

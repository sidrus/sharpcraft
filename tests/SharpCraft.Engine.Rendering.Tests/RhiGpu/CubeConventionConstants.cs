using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>CubeConvention.hlsl</c>. <see cref="SourceIndex"/> is read only by <c>CSSample</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct CubeConventionConstants(uint SourceIndex, uint OutputIndex, uint Size);

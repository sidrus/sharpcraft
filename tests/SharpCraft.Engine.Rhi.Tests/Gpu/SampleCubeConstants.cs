using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

/// <summary>
/// The pass constants of <c>SampleCube.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct SampleCubeConstants(uint SourceIndex, uint OutputIndex, float Level);

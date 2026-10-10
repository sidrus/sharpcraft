using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

/// <summary>
/// The pass constants of <c>SampleArray.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct SampleArrayConstants(uint SourceIndex, uint OutputIndex, uint LayerCount);

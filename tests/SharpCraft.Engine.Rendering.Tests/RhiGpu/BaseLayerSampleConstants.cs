using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>BaseLayerSample.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct BaseLayerSampleConstants(Vector2 Uv, uint RegionIndex, uint OutputIndex);

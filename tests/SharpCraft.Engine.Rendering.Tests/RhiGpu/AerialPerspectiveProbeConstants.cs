using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>AerialPerspectiveProbe.hlsl</c>. <see cref="OutputOffset"/> is the byte offset of the probe's <c>float4</c> in the output buffer.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct AerialPerspectiveProbeConstants(
    Vector3 Direction,
    uint OutputIndex,
    Vector2 Uv,
    float Distance,
    uint AtlasIndex,
    uint OutputOffset);

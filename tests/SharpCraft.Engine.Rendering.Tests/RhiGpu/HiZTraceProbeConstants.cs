using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>HiZTraceProbe.hlsl</c>, which traces one ray from <see cref="Start"/> to <see cref="End"/>, each a
/// top-left screen uv and a reversed-Z depth.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct HiZTraceProbeConstants(
    Vector3 Start,
    float Near,
    Vector3 End,
    float Thickness,
    Vector2 BaseSize,
    uint MipCount,
    uint MaxIterations,
    uint HiZIndex,
    uint OutputIndex);

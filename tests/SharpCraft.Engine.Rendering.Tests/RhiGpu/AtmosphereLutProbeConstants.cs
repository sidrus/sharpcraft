using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>AtmosphereLutProbe.hlsl</c>. <see cref="OutputOffset"/> is the byte offset of the probe's <c>float4</c> in the output buffer.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct AtmosphereLutProbeConstants(
    Vector3 Direction,
    uint OutputIndex,
    float Radius,
    float CosZenith,
    uint SkyViewIndex,
    uint OutputOffset,
    float NightSkyLuminance);

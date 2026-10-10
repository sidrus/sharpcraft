using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>IblSkyCaptureProbe.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct IblSkyCaptureProbeConstants(
    Vector3 ViewDirection,
    uint OutputIndex,
    Vector3 ToSun,
    float MieG,
    Vector3 SunColor,
    float SunIlluminance,
    float NightSkyLuminance);

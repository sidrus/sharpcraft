using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The constant buffer of <c>ShadowSample.hlsl</c>, which evaluates <c>CalcShadowCsm</c> over a square grid of points in the XZ plane around <see cref="Center"/>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct ShadowSampleConstants(
    Matrix4x4 LightSpace,
    Vector3 Center,
    uint Layer,
    Vector3 Normal,
    float PenumbraScale,
    Vector3 LightDir,
    float DepthRange,
    float TexelSize,
    float GridSpacing,
    uint GridCount,
    uint MapIndex);

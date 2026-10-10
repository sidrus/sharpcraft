using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>SkyRadiance.hlsl</c>. <see cref="SunDirection"/> points toward the sun, and <see cref="ViewDirection"/> is read only by <c>CSRadiance</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct SkyProbeConstants(Vector3 SunDirection, uint OutputIndex, Vector3 SunIlluminance, float MieG, Vector3 ViewDirection);

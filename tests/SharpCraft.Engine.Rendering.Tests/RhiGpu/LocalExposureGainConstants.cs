using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The pass constants of <c>LocalExposureGain.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct LocalExposureGainConstants(float RegionLog, float FrameLog, float PixelLog, float Strength, uint OutputIndex);

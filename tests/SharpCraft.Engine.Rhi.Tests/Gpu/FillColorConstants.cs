using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

/// <summary>
/// The pass constants of <c>FillColor.hlsl</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct FillColorConstants(Vector4 Color);

using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The size and format of a <see cref="ProbeRenderTarget"/>.
/// </summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="Format">The color format.</param>
public sealed record ProbeTargetSize(int Width, int Height, Format Format);

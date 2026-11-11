using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The scene depth and the contact shadows of one <see cref="ContactShadowScene"/> frame, each in the red channel of row-major texels.
/// </summary>
/// <param name="Depth">The scene depth.</param>
/// <param name="Shadows">The contact shadows.</param>
public sealed record ContactShadowFrame(Vector4[] Depth, Vector4[] Shadows);

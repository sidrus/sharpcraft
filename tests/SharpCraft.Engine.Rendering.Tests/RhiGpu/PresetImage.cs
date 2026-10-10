using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// One frame of a <see cref="SyntheticPreset"/> scene.
/// </summary>
/// <param name="Display">The display-referred texels in row-major order.</param>
/// <param name="Luminance">The scene radiance in cd/m² before the output transform, with the pre-exposure divided out, in row-major order.</param>
public sealed record PresetImage(Vector4[] Display, Vector4[] Luminance);

using System.Numerics;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// One captured frame of <see cref="SyntheticScene"/>.
/// </summary>
/// <param name="Display">The display-referred texels in row-major order.</param>
/// <param name="SceneColor">The pre-exposed scene radiance before the output transform, in row-major order.</param>
/// <param name="PassNames">The names of the passes the frame's graph declared, in order.</param>
/// <param name="PreExposure">The pre-exposure the frame was shaded with.</param>
/// <param name="SceneSize">The size of the scene color the frame rendered.</param>
public sealed record SyntheticFrame(Vector4[] Display, Vector4[] SceneColor, IReadOnlyList<string> PassNames, float PreExposure, Extent2D SceneSize);

using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the output transform composites and the display target it writes.
/// </summary>
/// <param name="SceneColor">The resolved HDR scene color.</param>
/// <param name="Target">The imported display target.</param>
/// <param name="TargetSize">The display target's size, which the scene is upscaled to.</param>
/// <param name="TargetFormat">The display target's format.</param>
/// <param name="Exposure">The adapted exposure the scene is multiplied by.</param>
/// <param name="Bloom">The bloom pyramid's result, or null when the frame has no bloom.</param>
/// <param name="BloomStrength">How far the scene is lerped toward the bloom.</param>
/// <param name="LocalExposure">The local exposure levels, or null when the frame has no local exposure.</param>
public sealed record OutputDraw(
    TextureRef SceneColor,
    TextureRef Target,
    Extent2D TargetSize,
    Format TargetFormat,
    ExposureViews Exposure,
    TextureRef? Bloom,
    float BloomStrength,
    LocalExposureLevels? LocalExposure);

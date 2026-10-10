using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the volumetric fog passes read and blend into.
/// </summary>
/// <param name="Targets">The scene color the fog blends into and the opaque depth the march ends at, which needs <c>ShaderResource</c> usage.</param>
/// <param name="ShadowMap">The cascade array the frame constants index, or null when the frame has no shadow map.</param>
/// <param name="Density">The scattering and extinction coefficient at the fog floor, per meter.</param>
/// <param name="Extinction">The extra extinction of haze that attenuates without scattering, per meter.</param>
/// <param name="Intensity">Scales the in-scatter and fades the extinction toward none.</param>
/// <param name="Samples">The number of march steps along each view ray.</param>
/// <param name="FrameIndex">The frame number, which animates the march's dither over eight frames.</param>
public sealed record VolumetricDraw(
    SceneTargets Targets,
    TextureRef? ShadowMap,
    float Density,
    float Extinction,
    float Intensity,
    int Samples,
    int FrameIndex);

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the aerial perspective passes read and blend into.
/// </summary>
/// <param name="Targets">The scene color the composite blends into and the scene depth it reads, which needs <c>ShaderResource</c> usage.</param>
/// <param name="Luts">The frame's atmosphere LUTs, of which the atlas pass samples the transmittance and the multiple scattering.</param>
public sealed record AerialPerspectiveDraw(SceneTargets Targets, AtmosphereLuts Luts);

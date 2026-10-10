namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The uniform inputs <see cref="OutputTransformProbe"/> resolves through the output transform.
/// </summary>
/// <param name="SceneLuminance">The value of every channel of every scene texel.</param>
/// <param name="Gain">The adapted exposure the exposure buffer holds.</param>
/// <param name="BloomLuminance">The value of every channel of every bloom texel.</param>
/// <param name="BloomStrength">How far the scene is lerped toward the bloom, with 0 leaving the bloom composite off.</param>
public sealed record OutputTransformCase(float SceneLuminance, float Gain, float BloomLuminance = 0.0f, float BloomStrength = 0.0f);

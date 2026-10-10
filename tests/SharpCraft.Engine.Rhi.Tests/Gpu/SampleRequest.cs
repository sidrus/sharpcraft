using System.Numerics;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

/// <summary>
/// Samples of one texture through one fixed sampler.
/// </summary>
/// <param name="Texture">The texture.</param>
/// <param name="View">The texture's sampled view.</param>
/// <param name="Slot">The sampler.</param>
/// <param name="Coordinates">Each sample's texture coordinates in X and Y, explicit level of detail in Z, and comparison reference in W.</param>
public sealed record SampleRequest(ProbeTexture Texture, BindlessIndex View, SamplerSlot Slot, IReadOnlyList<Vector4> Coordinates);

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes a compute pipeline.
/// </summary>
/// <param name="Compute">The compute shader.</param>
public sealed record ComputePipelineDesc(ShaderBytecode Compute);

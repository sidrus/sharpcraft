namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// Identifies a cached compute pipeline by its manifest shader name.
/// </summary>
/// <param name="ComputeShader">The manifest name of the compute shader.</param>
public sealed record ComputePipelineKey(string ComputeShader);

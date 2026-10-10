namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A generation-checked reference to a graphics or compute pipeline.
/// </summary>
/// <param name="Index">The slot in the device's pipeline pool.</param>
/// <param name="Generation">The slot generation, which rejects a handle whose pipeline was released.</param>
public readonly record struct PipelineHandle(uint Index, uint Generation);

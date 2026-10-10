namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>GPU time one render graph pass took.</summary>
public readonly record struct PassTiming(string Name, double Milliseconds);

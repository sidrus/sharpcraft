namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The blocks from <paramref name="Min"/> to <paramref name="Max"/>, both inclusive.
/// </summary>
public readonly record struct BlockBox((int X, int Y, int Z) Min, (int X, int Y, int Z) Max);

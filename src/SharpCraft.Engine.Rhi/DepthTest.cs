namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The depth attachment format and depth testing of a graphics pipeline.
/// </summary>
/// <param name="Format">The depth attachment format.</param>
/// <param name="Compare">The comparison a fragment must pass.</param>
/// <param name="Write">Whether passing fragments write their depth.</param>
/// <param name="Clamp">Whether fragment depth is clamped to the viewport depth range instead of clipped, as shadow casters need.</param>
public sealed record DepthTest(Format Format, DepthCompare Compare, bool Write, bool Clamp = false);

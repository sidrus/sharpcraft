using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// What an <see cref="AerialPerspectiveRig"/> frame reads back.
/// </summary>
/// <param name="Scene">The scene color texels after the composite, row by row.</param>
/// <param name="Probes">One value per query, in query order.</param>
public sealed record AerialPerspectiveFrame(Vector4[] Scene, Vector4[] Probes);

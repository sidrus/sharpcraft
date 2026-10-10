using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The camera the light cluster tests cull against.
/// </summary>
/// <param name="Position">The camera's world position.</param>
/// <param name="View">Transforms a world position into view space.</param>
/// <param name="Projection">The reversed-Z perspective projection.</param>
public sealed record ClusterCamera(Vector3 Position, Matrix4x4 View, Matrix4x4 Projection);

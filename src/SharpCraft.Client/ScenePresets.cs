using SharpCraft.Sdk.Physics.Collision;
using System.Numerics;

namespace SharpCraft.Client;

/// <summary>
/// The debug scenes that <c>--scene</c> selects.
/// </summary>
public static class ScenePresets
{
    private const int Seed = 42;
    private const float Noon = 12f;
    private const float East = 90f;

    private static readonly Vector3 _lakeOverlook = new(-23.5f, 80f, 0.5f);

    /// <summary>
    /// Every preset, in the order invalid-argument messages list them.
    /// </summary>
    public static IReadOnlyList<ScenePreset> All { get; } =
    [
        new("noon", Seed, Noon, _lakeOverlook, East, -15f),
        new("dawn", Seed, 5.5f, _lakeOverlook, East, -15f),
        new("night", Seed, 22f, _lakeOverlook, East, -15f),
        new("cave", Seed, Noon, new Vector3(-54.5f, 64f, 0.5f), East, -10f)
        {
            ClearedRegion = new Aabb(new Vector3(-56f, 64f, -4f), new Vector3(-44f, 69f, 5f))
        },
        new("underwater", Seed, Noon, new Vector3(14.5f, 58f, 0.5f), East, 0f)
    ];
}

using SharpCraft.Sdk.Jobs;
using System.Collections.Concurrent;

namespace SharpCraft.Engine.Tests.Jobs;

public sealed class RecordingParallelJob : IParallelJob
{
    private readonly ConcurrentBag<int> _indices = [];

    public IReadOnlyList<int> Indices => _indices.Order().ToList();

    public void Execute(int index) => _indices.Add(index);
}

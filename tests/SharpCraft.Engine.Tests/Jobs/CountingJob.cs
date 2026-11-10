using SharpCraft.Sdk.Jobs;

namespace SharpCraft.Engine.Tests.Jobs;

public sealed class CountingJob : IJob
{
    private int _executions;

    public int Executions => Volatile.Read(ref _executions);

    public void Execute() => Interlocked.Increment(ref _executions);
}

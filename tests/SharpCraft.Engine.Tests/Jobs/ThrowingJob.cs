using SharpCraft.Sdk.Jobs;

namespace SharpCraft.Engine.Tests.Jobs;

public sealed class ThrowingJob(Exception exception) : IJob
{
    public void Execute() => throw exception;
}

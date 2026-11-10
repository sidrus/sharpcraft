using SharpCraft.Sdk.Jobs;

namespace SharpCraft.Engine.Tests.Jobs;

/// <summary>
/// Holds its worker inside <see cref="Execute"/> until released, so a test can control what is running and what is still queued.
/// </summary>
public sealed class GatedJob : IJob, IDisposable
{
    private static readonly TimeSpan _startTimeout = TimeSpan.FromSeconds(10);

    private readonly ManualResetEventSlim _started = new();
    private readonly ManualResetEventSlim _released = new();

    public void Execute()
    {
        _started.Set();
        _released.Wait();
    }

    public void WaitUntilStarted()
    {
        if (!_started.Wait(_startTimeout))
        {
            throw new TimeoutException();
        }
    }

    public void Release() => _released.Set();

    public void Dispose()
    {
        _started.Dispose();
        _released.Dispose();
    }
}

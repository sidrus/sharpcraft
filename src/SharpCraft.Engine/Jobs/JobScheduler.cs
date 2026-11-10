using SharpCraft.Sdk.Jobs;

namespace SharpCraft.Engine.Jobs;

public sealed class JobScheduler : IJobScheduler, IDisposable
{
    private readonly object _gate = new();
    private readonly Queue<JobBatch> _queue = new();
    private readonly Thread[] _workers;
    private bool _disposed;

    public JobScheduler(int workerCount)
    {
        _workers = new Thread[workerCount];
        for (var index = 0; index < workerCount; index++)
        {
            _workers[index] = new Thread(RunWorker)
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal,
                Name = $"SharpCraft job worker {index}"
            };
            _workers[index].Start();
        }
    }

    /// <inheritdoc />
    public Task Schedule(IJob job) => Enqueue(new JobBatch(_ => job.Execute(), 1));

    /// <inheritdoc />
    public Task ScheduleParallel(IParallelJob job, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return count == 0 ? Task.CompletedTask : Enqueue(new JobBatch(job.Execute, count));
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            while (_queue.TryDequeue(out var batch))
            {
                batch.Cancel();
            }

            Monitor.PulseAll(_gate);
        }

        foreach (var worker in _workers)
        {
            worker.Join();
        }
    }

    private Task Enqueue(JobBatch batch)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _queue.Enqueue(batch);
            Monitor.PulseAll(_gate);
        }

        return batch.Completion;
    }

    private void RunWorker()
    {
        while (TakeOrWait() is { } work)
        {
            work.Batch.Run(work.Index);
        }
    }

    private (JobBatch Batch, int Index)? TakeOrWait()
    {
        lock (_gate)
        {
            while (!_disposed)
            {
                if (TryTake() is { } work)
                {
                    return work;
                }

                Monitor.Wait(_gate);
            }

            return null;
        }
    }

    private (JobBatch Batch, int Index)? TryTake()
    {
        if (!_queue.TryPeek(out var head))
        {
            return null;
        }

        var index = head.Claim();
        if (head.IsFullyClaimed)
        {
            _queue.Dequeue();
        }

        return (head, index);
    }
}

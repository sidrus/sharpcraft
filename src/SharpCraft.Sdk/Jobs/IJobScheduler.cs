namespace SharpCraft.Sdk.Jobs;

/// <summary>
/// Runs jobs on dedicated background workers below normal priority, in the order they were scheduled.
/// </summary>
public interface IJobScheduler
{
    /// <summary>
    /// Queues a job and returns a task that completes when it has run, faults with what it threw, or is canceled if the scheduler shuts down first.
    /// </summary>
    Task Schedule(IJob job);

    /// <summary>
    /// Queues every index from zero to <paramref name="count"/> and returns a task that completes when all of them have run.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    Task ScheduleParallel(IParallelJob job, int count);
}

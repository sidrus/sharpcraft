using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Jobs;

namespace SharpCraft.Engine.Tests.Jobs;

public class JobSchedulerTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    private readonly Faker _faker = new();

    [Fact]
    public async Task Schedule_WhenTheJobRuns_ShouldCompleteAfterExecutingItOnce()
    {
        using var scheduler = new JobScheduler(_faker.Random.Int(1, 4));
        var job = new CountingJob();

        await scheduler.Schedule(job);

        job.Executions.Should().Be(1);
    }

    [Fact]
    public async Task ScheduleParallel_WhenAwaited_ShouldHaveRunEveryIndexOnce()
    {
        using var scheduler = new JobScheduler(_faker.Random.Int(1, 4));
        var count = _faker.Random.Int(1, 500);
        var job = new RecordingParallelJob();

        await scheduler.ScheduleParallel(job, count);

        job.Indices.Should().Equal(Enumerable.Range(0, count));
    }

    [Fact]
    public async Task ScheduleParallel_WhenSeveralWorkersAreIdle_ShouldRunIndicesConcurrently()
    {
        var workerCount = _faker.Random.Int(2, 4);
        using var scheduler = new JobScheduler(workerCount);
        var job = new RendezvousParallelJob(workerCount);

        await scheduler.ScheduleParallel(job, workerCount);

        job.ThreadCount.Should().Be(workerCount);
    }

    [Fact]
    public async Task Schedule_WhenTheJobThrows_ShouldFaultTheTaskWithTheException()
    {
        using var scheduler = new JobScheduler(_faker.Random.Int(1, 4));
        var expected = new InvalidOperationException(_faker.Lorem.Sentence());

        var schedule = () => scheduler.Schedule(new ThrowingJob(expected));

        var thrown = await schedule.Should().ThrowAsync<InvalidOperationException>();
        thrown.Which.Should().BeSameAs(expected);
    }

    [Fact]
    public async Task Dispose_WhenJobsAreStillQueued_ShouldCancelTheirTasks()
    {
        using var gate = new GatedJob();
        using var scheduler = new JobScheduler(1);
        try
        {
            _ = scheduler.Schedule(gate);
            gate.WaitUntilStarted();
            var queued = scheduler.Schedule(new CountingJob());
            _ = Task.Run(scheduler.Dispose);

            var awaitQueued = () => queued.WaitAsync(_timeout);

            await awaitQueued.Should().ThrowAsync<TaskCanceledException>();
        }
        finally
        {
            gate.Release();
        }
    }

    [Fact]
    public async Task Dispose_WhenAJobIsRunning_ShouldReturnOnlyAfterItCompletes()
    {
        using var gate = new GatedJob();
        var scheduler = new JobScheduler(1);
        var running = scheduler.Schedule(gate);
        gate.WaitUntilStarted();
        var disposing = Task.Run(scheduler.Dispose);
        gate.Release();

        await disposing.WaitAsync(_timeout);

        running.Status.Should().Be(TaskStatus.RanToCompletion);
    }

    [Fact]
    public void Schedule_WhenDisposed_ShouldThrowObjectDisposedException()
    {
        var scheduler = new JobScheduler(_faker.Random.Int(1, 4));
        scheduler.Dispose();

        Action schedule = () => scheduler.Schedule(new CountingJob());

        schedule.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void ScheduleParallel_WhenCountIsZero_ShouldReturnACompletedTask()
    {
        using var scheduler = new JobScheduler(_faker.Random.Int(1, 4));

        var scheduled = scheduler.ScheduleParallel(new RecordingParallelJob(), 0);

        scheduled.Status.Should().Be(TaskStatus.RanToCompletion);
    }

    [Fact]
    public void ScheduleParallel_WhenCountIsNegative_ShouldThrowArgumentOutOfRangeException()
    {
        using var scheduler = new JobScheduler(_faker.Random.Int(1, 4));

        Action schedule = () => scheduler.ScheduleParallel(new RecordingParallelJob(), -_faker.Random.Int(1, 100));

        schedule.Should().Throw<ArgumentOutOfRangeException>();
    }
}

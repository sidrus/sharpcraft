namespace SharpCraft.Engine.Jobs;

internal sealed class JobBatch(Action<int> run, int count)
{
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly int _count = count;
    private int _next;
    private int _remaining = count;
    private List<Exception>? _errors;

    public Task Completion => _completion.Task;

    public bool IsFullyClaimed => _next == _count;

    public int Claim() => _next++;

    public void Cancel() => _completion.TrySetCanceled();

    public void Run(int index)
    {
        try
        {
            run(index);
        }
        catch (Exception exception)
        {
            lock (_completion)
            {
                (_errors ??= []).Add(exception);
            }
        }

        if (Interlocked.Decrement(ref _remaining) > 0)
        {
            return;
        }

        if (_errors is { } errors)
        {
            _completion.TrySetException(errors);
            return;
        }

        _completion.TrySetResult();
    }
}

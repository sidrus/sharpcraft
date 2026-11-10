namespace SharpCraft.Sdk.Jobs;

/// <summary>
/// Work split into independent indices that job workers run concurrently.
/// </summary>
public interface IParallelJob
{
    /// <summary>
    /// Runs the work for one index.
    /// </summary>
    void Execute(int index);
}

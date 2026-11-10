namespace SharpCraft.Sdk.Jobs;

/// <summary>
/// A unit of work that runs once on a job worker thread.
/// </summary>
public interface IJob
{
    /// <summary>
    /// Runs the work.
    /// </summary>
    void Execute();
}

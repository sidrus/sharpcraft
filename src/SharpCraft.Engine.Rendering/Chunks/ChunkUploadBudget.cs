namespace SharpCraft.Engine.Rendering.Chunks;

/// <summary>
/// Decides how many queued chunk uploads fit in one frame.
/// </summary>
public static class ChunkUploadBudget
{
    /// <summary>
    /// Counts the leading uploads whose sizes sum to at most the budget, and always at least one when any are queued.
    /// </summary>
    /// <param name="sizes">The queued upload sizes in bytes, in upload order.</param>
    /// <param name="budget">The bytes one frame may upload.</param>
    /// <returns>The number of leading uploads to make this frame.</returns>
    public static int CountFitting(IReadOnlyList<long> sizes, long budget)
    {
        var total = 0L;
        for (var index = 0; index < sizes.Count; index++)
        {
            total += sizes[index];
            if (total > budget && index > 0)
            {
                return index;
            }
        }

        return sizes.Count;
    }
}

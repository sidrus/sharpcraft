namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// Sizes compute dispatches.
/// </summary>
public static class ComputeGroups
{
    /// <summary>
    /// Returns the number of thread groups that covers every item.
    /// </summary>
    /// <param name="items">The items along one dimension.</param>
    /// <param name="groupSize">The threads per group along that dimension.</param>
    /// <returns>The group count.</returns>
    public static int Count(int items, int groupSize) => (items + groupSize - 1) / groupSize;
}

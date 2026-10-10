namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>Converts resolved GPU timestamp pairs into per-pass timings.</summary>
public static class PassTimings
{
    /// <summary>
    /// Timing for each pass, where ticks 2i and 2i + 1 are the begin and end timestamps of pass i.
    /// </summary>
    public static IReadOnlyList<PassTiming> FromTimestamps(
        IReadOnlyList<string> passNames,
        IReadOnlyList<ulong> ticks,
        double periodNanoseconds)
    {
        if (ticks.Count < passNames.Count * 2)
        {
            throw new ArgumentException(
                $"{passNames.Count} passes need {passNames.Count * 2} timestamps, but {ticks.Count} were resolved.",
                nameof(ticks));
        }

        var timings = new PassTiming[passNames.Count];
        for (var i = 0; i < timings.Length; i++)
        {
            var begin = ticks[2 * i];
            var end = ticks[(2 * i) + 1];
            var elapsed = end > begin ? (end - begin) * periodNanoseconds / 1e6 : 0.0;
            timings[i] = new PassTiming(passNames[i], elapsed);
        }

        return timings;
    }
}

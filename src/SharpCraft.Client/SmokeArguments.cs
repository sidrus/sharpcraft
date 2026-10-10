using System.Globalization;

namespace SharpCraft.Client;

/// <summary>
/// Reads the smoke-run frame count from the command line.
/// </summary>
public static class SmokeArguments
{
    private const string Flag = "--smoke-frames";

    /// <summary>
    /// Returns the frame count named by <c>--smoke-frames</c>, or null when the flag is absent.
    /// </summary>
    /// <exception cref="ArgumentException">The flag has no value or its value is not a positive integer.</exception>
    public static int? Parse(IReadOnlyList<string> args)
    {
        var index = args
            .ToList()
            .IndexOf(Flag);

        if (index < 0)
        {
            return null;
        }

        if (index + 1 >= args.Count
            || !int.TryParse(args[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var frames)
            || frames <= 0)
        {
            throw new ArgumentException($"{Flag} needs a positive frame count.", nameof(args));
        }

        return frames;
    }
}

namespace SharpCraft.Client;

/// <summary>
/// Reads the debug scene preset from the command line.
/// </summary>
public static class SceneArguments
{
    private const string Flag = "--scene";

    /// <summary>
    /// Returns the preset named by <c>--scene</c>, or null when the flag is absent.
    /// </summary>
    /// <exception cref="ArgumentException">The flag has no value or names an unknown preset.</exception>
    public static ScenePreset? Parse(IReadOnlyList<string> args)
    {
        var index = args
            .ToList()
            .IndexOf(Flag);

        if (index < 0)
        {
            return null;
        }

        var names = string.Join(", ", ScenePresets.All.Select(preset => preset.Name));
        if (index + 1 >= args.Count)
        {
            throw new ArgumentException($"{Flag} needs a value: {names}.", nameof(args));
        }

        var value = args[index + 1];
        return ScenePresets.All.FirstOrDefault(preset => preset.Name == value)
            ?? throw new ArgumentException($"Unknown scene '{value}'. Expected {names}.", nameof(args));
    }
}

namespace SharpCraft.Client;

/// <summary>
/// Reads the renderer choice from the command line.
/// </summary>
public static class RendererArguments
{
    private const string Flag = "--renderer";
    private const string ValidValues = "auto, d3d12 or vulkan";

    /// <summary>
    /// Returns the choice named by <c>--renderer</c>, or <see cref="RendererChoice.Auto"/> when the flag is absent.
    /// </summary>
    /// <exception cref="ArgumentException">The flag has no value or names an unknown renderer.</exception>
    public static RendererChoice Parse(IReadOnlyList<string> args)
    {
        var index = args
            .ToList()
            .IndexOf(Flag);

        if (index < 0)
        {
            return RendererChoice.Auto;
        }

        if (index + 1 >= args.Count)
        {
            throw new ArgumentException($"{Flag} needs a value: {ValidValues}.", nameof(args));
        }

        return args[index + 1] switch
        {
            "auto" => RendererChoice.Auto,
            "d3d12" => RendererChoice.D3D12,
            "vulkan" => RendererChoice.Vulkan,
            var value => throw new ArgumentException($"Unknown renderer '{value}'. Expected {ValidValues}.", nameof(args))
        };
    }
}

namespace SharpCraft.Client;

/// <summary>
/// Reads the renderer choice from the command line.
/// </summary>
public static class RendererArguments
{
    private const string Flag = "--renderer";

    /// <summary>
    /// Returns the choice named by <c>--renderer</c>, or <see cref="RendererChoice.LegacyGl"/> when the flag is absent.
    /// </summary>
    /// <exception cref="ArgumentException">The flag has no value or names an unknown renderer.</exception>
    public static RendererChoice Parse(IReadOnlyList<string> args)
    {
        var index = args
            .ToList()
            .IndexOf(Flag);

        if (index < 0)
        {
            return RendererChoice.LegacyGl;
        }

        if (index + 1 >= args.Count)
        {
            throw new ArgumentException($"{Flag} needs a value: legacy-gl, d3d12 or vulkan.", nameof(args));
        }

        return args[index + 1] switch
        {
            "legacy-gl" => RendererChoice.LegacyGl,
            "d3d12" => RendererChoice.D3D12,
            "vulkan" => RendererChoice.Vulkan,
            var value => throw new ArgumentException($"Unknown renderer '{value}'. Expected legacy-gl, d3d12 or vulkan.", nameof(args))
        };
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The shader manifest, <c>shaders.json</c>, listing every shader the build compiles.
/// </summary>
/// <param name="Shaders">The manifest entries.</param>
public sealed record ShaderManifest(IReadOnlyList<ShaderManifestEntry> Shaders)
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    /// <summary>
    /// Reads a manifest file.
    /// </summary>
    /// <param name="path">The path of <c>shaders.json</c>.</param>
    /// <returns>The parsed manifest.</returns>
    public static ShaderManifest Load(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<ShaderManifest>(stream, _jsonOptions) ?? throw new InvalidDataException($"Shader manifest '{path}' is empty.");
    }
}

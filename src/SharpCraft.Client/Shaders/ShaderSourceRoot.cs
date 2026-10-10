using System.Reflection;

namespace SharpCraft.Client.Shaders;

/// <summary>
/// Locates the HLSL source tree that Debug builds watch for hot reload.
/// </summary>
public static class ShaderSourceRoot
{
    private const string MetadataKey = "ShaderSourceRoot";

    /// <summary>
    /// Reads the shader source root that the build stamped into the client assembly's metadata.
    /// </summary>
    /// <returns>The full path of the shader source root.</returns>
    /// <exception cref="InvalidOperationException">The assembly carries no <c>ShaderSourceRoot</c> metadata.</exception>
    public static string Read() =>
        typeof(ShaderSourceRoot).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == MetadataKey)
            ?.Value
        ?? throw new InvalidOperationException($"The client assembly has no {MetadataKey} metadata.");
}

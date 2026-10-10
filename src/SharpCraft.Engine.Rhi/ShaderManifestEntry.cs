namespace SharpCraft.Engine.Rhi;

/// <summary>
/// One compiled shader named in <c>shaders.json</c>.
/// </summary>
/// <param name="Name">The output name the runtime loads the shader by.</param>
/// <param name="Source">The entry-point file, relative to the shader source root.</param>
/// <param name="EntryPoint">The entry point function.</param>
/// <param name="Stage">The pipeline stage.</param>
/// <param name="Defines">Preprocessor defines, each <c>NAME</c> or <c>NAME=VALUE</c>.</param>
public sealed record ShaderManifestEntry(string Name, string Source, string EntryPoint, ShaderStage Stage, IReadOnlyList<string> Defines);

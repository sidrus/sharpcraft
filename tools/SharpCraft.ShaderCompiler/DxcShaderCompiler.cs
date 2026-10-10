using SharpCraft.Engine.Rhi;
using Vortice.Dxc;

namespace SharpCraft.ShaderCompiler;

/// <summary>
/// Compiles manifest entries with DXC to DXIL and to SPIR-V that is checked against the binding model.
/// </summary>
/// <param name="options">The source root, include directories, and configuration.</param>
public sealed class DxcShaderCompiler(ShaderCompilerOptions options) : IDisposable
{
    private static readonly string[] _commonArguments = ["-HV", "2021", "-Zpr", "-WX"];

    private static readonly string[] _spirvArguments =
    [
        "-spirv",
        "-fspv-target-env=vulkan1.3",
        "-fvk-use-dx-layout",
        "-fvk-bind-resource-heap", "0", "0",
        "-fvk-bind-sampler-heap", "1", "0",
        "-fvk-support-nonzero-base-instance",
        "-fvk-use-dx-position-w"
    ];

    private static readonly string[] _releaseArguments = ["-O3"];

    private static readonly string[] _dxilDebugArguments = ["-Zi", "-Qembed_debug"];

    private static readonly string[] _spirvDebugArguments = ["-fspv-debug=vulkan-with-source"];

    private readonly IDxcUtils _utils = Dxc.CreateDxcUtils();
    private readonly IDxcCompiler3 _compiler = Dxc.CreateDxcCompiler<IDxcCompiler3>();

    /// <summary>
    /// Compiles one manifest entry.
    /// </summary>
    /// <param name="entry">The entry to compile.</param>
    /// <param name="target">The bytecode format to produce.</param>
    /// <returns>The bytecode, diagnostics, and included files.</returns>
    public ShaderCompileResult Compile(ShaderManifestEntry entry, ShaderTarget target)
    {
        var sourcePath = Path.GetFullPath(Path.Combine(options.SourceRoot, entry.Source));
        using var includeHandler = new RecordingIncludeHandler(_utils);
        using var result = _compiler.Compile(File.ReadAllText(sourcePath), BuildArguments(entry, target), includeHandler);

        var diagnostics = DxcDiagnosticParser.Parse(result.GetErrors())
            .Select(diagnostic => diagnostic.File.Length == 0 ? diagnostic with { File = sourcePath } : diagnostic)
            .ToList();

        if (result.GetStatus().Failure)
        {
            if (!diagnostics.Exists(diagnostic => diagnostic.Severity == ShaderDiagnosticSeverity.Error))
            {
                diagnostics.Add(new ShaderDiagnostic(sourcePath, 0, 0, ShaderDiagnosticSeverity.Error, $"DXC failed with no diagnostic: {result.GetErrors()}"));
            }

            return new ShaderCompileResult(null, diagnostics, includeHandler.IncludedFiles);
        }

        var code = result.GetObjectBytecodeArray();
        if (target == ShaderTarget.Spirv)
        {
            diagnostics.AddRange(BindingModelValidator.Validate(SpirvBindingReflector.Reflect(code)).Select(violation => ToDiagnostic(violation, sourcePath)));
        }

        var bytecode = diagnostics.Exists(diagnostic => diagnostic.Severity == ShaderDiagnosticSeverity.Error) ? null : new ShaderBytecode(code, entry.EntryPoint);
        return new ShaderCompileResult(bytecode, diagnostics, includeHandler.IncludedFiles);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _compiler.Dispose();
        _utils.Dispose();
    }

    private string[] BuildArguments(ShaderManifestEntry entry, ShaderTarget target)
    {
        List<string> arguments =
        [
            Path.GetFullPath(Path.Combine(options.SourceRoot, entry.Source)),
            "-E", entry.EntryPoint,
            "-T", ToProfile(entry.Stage),
            .. _commonArguments
        ];

        if (target == ShaderTarget.Spirv)
        {
            arguments.AddRange(_spirvArguments);
        }

        arguments.AddRange((options.Debug, target) switch
        {
            (false, _) => _releaseArguments,
            (true, ShaderTarget.Dxil) => _dxilDebugArguments,
            (true, ShaderTarget.Spirv) => _spirvDebugArguments,
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, null)
        });

        foreach (var directory in options.IncludeDirectories)
        {
            arguments.Add("-I");
            arguments.Add(Path.GetFullPath(directory));
        }

        foreach (var define in entry.Defines)
        {
            arguments.Add("-D");
            arguments.Add(define);
        }

        return [.. arguments];
    }

    private static string ToProfile(ShaderStage stage) => stage switch
    {
        ShaderStage.Vertex => "vs_6_6",
        ShaderStage.Pixel => "ps_6_6",
        ShaderStage.Compute => "cs_6_6",
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null)
    };

    private static ShaderDiagnostic ToDiagnostic(BindingViolation violation, string sourcePath)
    {
        var message = violation.Kind switch
        {
            BindingViolationKind.StrayBinding => $"SPIR-V binding '{violation.Name}' is outside the binding model",
            BindingViolationKind.CounterBinding => $"SPIR-V binding '{violation.Name}' is a UAV counter; use atomics on a RWByteAddressBuffer instead",
            BindingViolationKind.OversizedPushConstants => $"Push-constant block '{violation.Name}' is larger than {BindingModelValidator.MaxPushConstantBytes} bytes",
            _ => throw new ArgumentOutOfRangeException(nameof(violation), violation.Kind, null)
        };

        return new ShaderDiagnostic(sourcePath, 0, 0, ShaderDiagnosticSeverity.Error, message);
    }
}

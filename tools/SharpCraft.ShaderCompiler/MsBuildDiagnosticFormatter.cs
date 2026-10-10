using SharpCraft.Engine.Rhi;

namespace SharpCraft.ShaderCompiler;

/// <summary>
/// Writes shader diagnostics in MSBuild's canonical error format.
/// </summary>
public static class MsBuildDiagnosticFormatter
{
    /// <summary>
    /// Formats one diagnostic as an MSBuild error or warning line.
    /// </summary>
    /// <param name="diagnostic">The diagnostic to format.</param>
    /// <returns>The line MSBuild reports at the diagnostic's file and position.</returns>
    public static string Format(ShaderDiagnostic diagnostic)
    {
        var category = diagnostic.Severity switch
        {
            ShaderDiagnosticSeverity.Error => "error SC0001",
            ShaderDiagnosticSeverity.Warning => "warning SC0002",
            _ => throw new ArgumentOutOfRangeException(nameof(diagnostic), diagnostic.Severity, null)
        };

        return $"{diagnostic.File}({diagnostic.Line},{diagnostic.Column}): {category}: {diagnostic.Message}";
    }
}

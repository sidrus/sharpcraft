using System.Globalization;
using System.Text.RegularExpressions;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.ShaderCompiler;

/// <summary>
/// Turns DXC's error output into shader diagnostics.
/// </summary>
public static partial class DxcDiagnosticParser
{
    /// <summary>
    /// Reads every error and warning from DXC's output.
    /// </summary>
    /// <param name="dxcOutput">The text DXC reported for one compile.</param>
    /// <returns>The diagnostics in output order.</returns>
    public static IReadOnlyList<ShaderDiagnostic> Parse(string dxcOutput) => dxcOutput
        .Split('\n')
        .Select(line => DiagnosticLine().Match(line.TrimEnd('\r')))
        .Where(match => match.Success)
        .Select(CreateDiagnostic)
        .ToList();

    private static ShaderDiagnostic CreateDiagnostic(Match match)
    {
        var severity = match.Groups["severity"].Value == "warning" ? ShaderDiagnosticSeverity.Warning : ShaderDiagnosticSeverity.Error;
        var hasLocation = match.Groups["file"].Success;

        return new ShaderDiagnostic(
            hasLocation ? match.Groups["file"].Value : string.Empty,
            hasLocation ? int.Parse(match.Groups["line"].Value, CultureInfo.InvariantCulture) : 0,
            hasLocation ? int.Parse(match.Groups["column"].Value, CultureInfo.InvariantCulture) : 0,
            severity,
            match.Groups["message"].Value);
    }

    [GeneratedRegex(@"^(?:(?<file>.+?):(?<line>\d+):(?<column>\d+): )?(?<severity>fatal error|error|warning): (?<message>.*)$")]
    private static partial Regex DiagnosticLine();
}

namespace SharpCraft.ShaderCompiler;

/// <summary>
/// Maps each compiled manifest entry to the source and include files it was built from.
/// </summary>
public sealed class ShaderDependencyIndex
{
    private readonly Dictionary<string, HashSet<string>> _filesByEntry = new(StringComparer.Ordinal);

    /// <summary>Replaces the files recorded for an entry.</summary>
    public void Record(string entryName, string sourcePath, IReadOnlyList<string> includedFiles)
    {
        var files = new HashSet<string>(includedFiles.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase)
        {
            Path.GetFullPath(sourcePath),
        };

        _filesByEntry[entryName] = files;
    }

    /// <summary>Names of every entry built from the given file, sorted ordinally.</summary>
    public IReadOnlyList<string> EntriesAffectedBy(string changedPath)
    {
        var path = Path.GetFullPath(changedPath);

        return
        [
            .. _filesByEntry
                .Where(pair => pair.Value.Contains(path))
                .Select(pair => pair.Key)
                .Order(StringComparer.Ordinal),
        ];
    }
}

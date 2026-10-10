using SharpGen.Runtime;
using Vortice.Dxc;

namespace SharpCraft.ShaderCompiler;

/// <summary>
/// Loads the include candidates DXC asks for from disk and records every file it loads.
/// </summary>
internal sealed class RecordingIncludeHandler(IDxcUtils utils) : CallbackBase, IDxcIncludeHandler
{
    private readonly List<IDxcBlobEncoding> _blobs = [];
    private readonly SortedSet<string> _includedFiles = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The full path of every file loaded so far.
    /// </summary>
    public IReadOnlyList<string> IncludedFiles => [.. _includedFiles];

    /// <inheritdoc/>
    public Result LoadSource(string fileName, out IDxcBlob? includeSource)
    {
        var path = Path.GetFullPath(fileName);
        if (!File.Exists(path))
        {
            includeSource = null;
            return Result.Fail;
        }

        var blob = utils.LoadFile(path, Dxc.DXC_CP_UTF8);
        blob.AddRef();
        _blobs.Add(blob);
        _includedFiles.Add(path);
        includeSource = blob;
        return Result.Ok;
    }

    /// <inheritdoc/>
    protected override void DisposeCore(bool disposing)
    {
        foreach (var blob in _blobs)
        {
            blob.Dispose();
        }

        _blobs.Clear();
    }
}

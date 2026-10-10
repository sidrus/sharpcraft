using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using SharpCraft.ShaderCompiler;

namespace SharpCraft.Client.Shaders;

/// <summary>
/// Watches the HLSL source tree in Debug builds, recompiles the entries a change affects for the active backend, and hands the bytecode to the pipeline library.
/// </summary>
/// <param name="pipelines">The library that swaps the new bytecode in at the next frame boundary.</param>
/// <param name="backend">The active backend, which decides whether entries compile to DXIL or SPIR-V.</param>
/// <param name="sourceRoot">The shader source root holding <c>shaders.json</c>.</param>
/// <param name="logger">Receives reloads, compile errors, and watcher errors.</param>
public sealed partial class ShaderHotReloader(PipelineLibrary pipelines, GpuBackend backend, string sourceRoot, ILogger<ShaderHotReloader> logger) : IDisposable
{
    private const string ManifestFileName = "shaders.json";

    private static readonly TimeSpan _settleDelay = TimeSpan.FromMilliseconds(100);
    private static readonly string[] _watchedFilters = ["*.hlsl", "*.hlsli", ManifestFileName];

    private readonly string _manifestPath = Path.GetFullPath(Path.Combine(sourceRoot, ManifestFileName));
    private readonly ShaderTarget _target = backend switch
    {
        GpuBackend.D3D12 => ShaderTarget.Dxil,
        GpuBackend.Vulkan => ShaderTarget.Spirv,
        _ => throw new ArgumentOutOfRangeException(nameof(backend), backend, null)
    };

    private readonly Channel<string> _changes = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _stopping = new();
    private readonly ShaderDependencyIndex _dependencies = new();
    private IReadOnlyList<ShaderManifestEntry> _entries = [];
    private FileSystemWatcher? _watcher;
    private Task? _worker;

    /// <summary>
    /// Starts watching the source tree and compiles every manifest entry once on a background task to learn its includes.
    /// </summary>
    public void Start()
    {
        var watcher = new FileSystemWatcher(sourceRoot)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite
        };
        foreach (var filter in _watchedFilters)
        {
            watcher.Filters.Add(filter);
        }

        watcher.Changed += OnSourceChanged;
        watcher.Created += OnSourceChanged;
        watcher.Renamed += OnSourceChanged;
        watcher.Error += OnWatcherError;
        watcher.EnableRaisingEvents = true;
        _watcher = watcher;
        _worker = Task.Run(() => RunAsync(_stopping.Token));
        LogWatching(sourceRoot, backend);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _watcher?.Dispose();
        _changes.Writer.TryComplete();
        _stopping.Cancel();
        _worker?.Wait();
        _stopping.Dispose();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        using var compiler = new DxcShaderCompiler(new ShaderCompilerOptions(sourceRoot, [sourceRoot], true));
        try
        {
            RunBatch(() => Seed(compiler));
            while (await _changes.Reader.WaitToReadAsync(cancellationToken))
            {
                await Task.Delay(_settleDelay, cancellationToken);
                var changedPaths = DrainChanges();
                RunBatch(() => Reload(compiler, changedPaths));
            }
        }
        catch (OperationCanceledException)
        {
            LogStopped();
        }
    }

    private void RunBatch(Action batch)
    {
        try
        {
            batch();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogReloadFailed(exception);
        }
    }

    private void Seed(DxcShaderCompiler compiler)
    {
        _entries = ShaderManifest.Load(_manifestPath).Shaders;
        foreach (var entry in _entries)
        {
            Compile(compiler, entry);
        }

        LogSeeded(_entries.Count);
    }

    private void Reload(DxcShaderCompiler compiler, HashSet<string> changedPaths)
    {
        var manifestChanged = changedPaths.Contains(_manifestPath);
        if (manifestChanged)
        {
            _entries = ShaderManifest.Load(_manifestPath).Shaders;
        }

        var affected = manifestChanged
            ? _entries
            : changedPaths
                .SelectMany(_dependencies.EntriesAffectedBy)
                .Distinct(StringComparer.Ordinal)
                .Select(name => _entries.FirstOrDefault(entry => entry.Name == name))
                .OfType<ShaderManifestEntry>()
                .ToList();
        foreach (var entry in affected)
        {
            var bytecode = Compile(compiler, entry);
            if (bytecode is not null)
            {
                pipelines.Replace(entry.Name, bytecode);
                LogShaderReloaded(entry.Name);
            }
        }
    }

    private ShaderBytecode? Compile(DxcShaderCompiler compiler, ShaderManifestEntry entry)
    {
        ShaderCompileResult result;
        try
        {
            result = compiler.Compile(entry, _target);
        }
        catch (IOException exception)
        {
            LogSourceUnreadable(entry.Name, exception);
            return null;
        }

        _dependencies.Record(entry.Name, Path.Combine(sourceRoot, entry.Source), result.IncludedFiles);
        if (result.Bytecode is null)
        {
            foreach (var diagnostic in result.Diagnostics)
            {
                LogCompileError(entry.Name, diagnostic.File, diagnostic.Line, diagnostic.Column, diagnostic.Message);
            }
        }

        return result.Bytecode;
    }

    private HashSet<string> DrainChanges()
    {
        var changedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (_changes.Reader.TryRead(out var path))
        {
            changedPaths.Add(Path.GetFullPath(path));
        }

        return changedPaths;
    }

    private void OnSourceChanged(object sender, FileSystemEventArgs args) => _changes.Writer.TryWrite(args.FullPath);

    private void OnWatcherError(object sender, ErrorEventArgs args) => LogWatcherFailed(args.GetException());
}

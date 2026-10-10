using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// Creates pipelines from manifest shaders on first request, caches them by key, and rebuilds them when a shader is replaced.
/// </summary>
/// <param name="device">The device that owns the pipelines.</param>
/// <param name="shaders">The compiled shaders the pipelines start from.</param>
public sealed class PipelineLibrary(IGpuDevice device, ShaderLibrary shaders) : IDisposable
{
    private readonly Dictionary<object, PipelineHandle> _pipelines = [];
    private readonly Dictionary<string, ShaderBytecode> _replacements = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ShaderBytecode> _pending = new(StringComparer.Ordinal);
    private readonly Lock _pendingLock = new();

    /// <summary>
    /// Returns the cached graphics pipeline for a key, creating it on first request.
    /// </summary>
    /// <param name="key">The pipeline key.</param>
    /// <returns>The pipeline.</returns>
    public PipelineHandle Get(GraphicsPipelineKey key) => GetOrCreate(key);

    /// <summary>
    /// Returns the cached compute pipeline for a key, creating it on first request.
    /// </summary>
    /// <param name="key">The pipeline key.</param>
    /// <returns>The pipeline.</returns>
    public PipelineHandle Get(ComputePipelineKey key) => GetOrCreate(key);

    /// <summary>
    /// Queues new bytecode for a shader until the next <see cref="ApplyPendingReplacements"/>. Safe to call from any thread.
    /// </summary>
    /// <param name="shaderName">The manifest name of the shader.</param>
    /// <param name="bytecode">The new bytecode.</param>
    public void Replace(string shaderName, ShaderBytecode bytecode)
    {
        lock (_pendingLock)
        {
            _pending[shaderName] = bytecode;
        }
    }

    /// <summary>
    /// Applies queued shader replacements at a frame boundary on the render thread, rebuilding and releasing every cached pipeline that uses a replaced shader.
    /// </summary>
    public void ApplyPendingReplacements()
    {
        HashSet<string> replaced;
        lock (_pendingLock)
        {
            if (_pending.Count == 0)
            {
                return;
            }

            foreach (var (name, bytecode) in _pending)
            {
                _replacements[name] = bytecode;
            }

            replaced = [.. _pending.Keys];
            _pending.Clear();
        }

        var affected = _pipelines.Keys
            .Where(key => ListShaders(key).Any(replaced.Contains))
            .ToList();
        foreach (var key in affected)
        {
            var rebuilt = Create(key);
            device.Release(_pipelines[key]);
            _pipelines[key] = rebuilt;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var pipeline in _pipelines.Values)
        {
            device.Release(pipeline);
        }

        _pipelines.Clear();
    }

    private static IEnumerable<string> ListShaders(object key) => key switch
    {
        GraphicsPipelineKey graphics => [graphics.VertexShader, graphics.PixelShader],
        ComputePipelineKey compute => [compute.ComputeShader],
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, null)
    };

    private PipelineHandle GetOrCreate(object key)
    {
        if (!_pipelines.TryGetValue(key, out var pipeline))
        {
            pipeline = Create(key);
            _pipelines[key] = pipeline;
        }

        return pipeline;
    }

    private PipelineHandle Create(object key) => key switch
    {
        GraphicsPipelineKey graphics => device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(Load(graphics.VertexShader), Load(graphics.PixelShader), ListColorFormats(graphics), graphics.Cull, graphics.Blend, graphics.Depth),
            $"{graphics.VertexShader} + {graphics.PixelShader}"),
        ComputePipelineKey compute => device.CreateComputePipeline(new ComputePipelineDesc(Load(compute.ComputeShader)), compute.ComputeShader),
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, null)
    };

    private static Format[] ListColorFormats(GraphicsPipelineKey key) => (key.ColorFormat, key.SecondColorFormat) switch
    {
        (Format.Unknown, _) => [],
        (var first, Format.Unknown) => [first],
        (var first, var second) => [first, second]
    };

    private ShaderBytecode Load(string name) => _replacements.GetValueOrDefault(name) ?? shaders.Load(name);
}

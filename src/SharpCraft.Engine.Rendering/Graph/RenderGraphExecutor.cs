using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Compiles a render graph and records it into a command list, pooling transient resources across executions.
/// Call <see cref="Execute"/> once per device frame.
/// </summary>
public sealed class RenderGraphExecutor : IDisposable
{
    private const int MaxIdleFrames = 3;
    private const int MaxTimedPasses = TimestampQueries.Capacity / 2;

    private readonly IGpuDevice _device;
    private readonly TransientPool<TransientKey<TextureDesc>, TextureHandle> _textures;
    private readonly TransientPool<TransientKey<BufferDesc>, BufferHandle> _buffers;
    private readonly Dictionary<TextureHandle, BindlessIndex> _transientViews = [];
    private readonly Dictionary<TextureHandle, (BindlessIndex View, long LastFrame)> _importViews = [];
    private readonly Dictionary<TextureHandle, TextureAccess> _textureEndStates = [];
    private readonly Dictionary<BufferHandle, BufferAccess> _bufferEndStates = [];
    private readonly PendingPassNames _pendingNames = new();
    private long _frame;

    /// <summary>
    /// Creates an executor that creates and releases its transients on <paramref name="device"/>.
    /// </summary>
    public RenderGraphExecutor(IGpuDevice device)
    {
        _device = device;
        _textures = new TransientPool<TransientKey<TextureDesc>, TextureHandle>(key => device.CreateTexture(key.Desc, key.Name), DestroyTexture, MaxIdleFrames);
        _buffers = new TransientPool<TransientKey<BufferDesc>, BufferHandle>(key => device.CreateBuffer(key.Desc, key.Name), device.Release, MaxIdleFrames);
    }

    /// <summary>
    /// GPU time of each timed pass in the latest frame whose timestamps completed, empty until one has.
    /// </summary>
    public IReadOnlyList<PassTiming> LastTimings { get; private set; } = [];

    /// <summary>
    /// Compiles the graph and records its surviving passes, their barriers, and the final barriers into <paramref name="commands"/>.
    /// </summary>
    public void Execute(RenderGraph graph, ICommandList commands)
    {
        var description = graph.Describe();
        var compiled = RenderGraphCompiler.Compile(description);
        RejectSubresourceColorAttachments(compiled);
        ReadCompletedTimings();
        _frame++;
        _textures.BeginFrame();
        _buffers.BeginFrame();
        var resources = BindResources(description, compiled);
        var context = new PassContext(commands, resources);
        for (var index = 0; index < compiled.Passes.Count; index++)
        {
            RecordPass(compiled.Passes[index], index, context);
        }

        _pendingNames.Record(commands.FrameNumber, ListTimedPassNames(compiled));
        IssueBarriers(commands, compiled.FinalBarriers, resources);
        RecordEndStates(compiled, resources);
        ReleaseStaleImportViews();
    }

    /// <summary>
    /// Returns the state the last execution left an imported texture in, when its import had no final state.
    /// </summary>
    public TextureAccess? FindEndState(TextureHandle texture) =>
        _textureEndStates.TryGetValue(texture, out var state) ? state : null;

    /// <summary>
    /// Returns the state the last execution left an imported buffer in, when its import had no final state.
    /// </summary>
    public BufferAccess? FindEndState(BufferHandle buffer) =>
        _bufferEndStates.TryGetValue(buffer, out var state) ? state : null;

    /// <summary>
    /// Releases every pooled transient and every cached view.
    /// </summary>
    public void Dispose()
    {
        _textures.DestroyAll();
        _buffers.DestroyAll();
        foreach (var entry in _importViews.Values)
        {
            _device.Release(entry.View);
        }

        _importViews.Clear();
    }

    private static void RejectSubresourceColorAttachments(CompiledGraph compiled)
    {
        foreach (var pass in compiled.Passes)
        {
            foreach (var color in pass.Attachments?.Colors ?? [])
            {
                if (color.MipLevel != 0 || color.Layer != 0)
                {
                    throw new NotSupportedException(
                        $"Pass '{pass.Name}' attaches mip {color.MipLevel} of layer {color.Layer} as a color target, and only mip 0 of layer 0 can be attached.");
                }
            }
        }
    }

    private static TextureViewDesc CreateWholeViewDesc(TextureDesc desc) =>
        (desc.Dimension, desc.ArrayLayers) switch
        {
            (TextureDimension.Cube, _) => new TextureViewDesc(desc.Format, 0, desc.MipLevels, TextureViewDimension.Cube, 0, desc.ArrayLayers),
            (_, > 1) => new TextureViewDesc(desc.Format, 0, desc.MipLevels, TextureViewDimension.Texture2DArray, 0, desc.ArrayLayers),
            _ => new TextureViewDesc(desc.Format, 0, desc.MipLevels)
        };

    private static HashSet<int> FindSampledTextures(GraphDescription description) =>
        description.Passes
            .SelectMany(pass => pass.Textures)
            .Where(use => use.Access.Layout == TextureLayout.ShaderResource)
            .Select(use => use.Texture.Index)
            .ToHashSet();

    private static TextureHandle ResolveTexture(GraphResourceTable resources, int index) =>
        resources.ResolveTexture(new TextureRef(index, TextureRef.AllMips, TextureRef.AllLayers));

    private static string[] ListTimedPassNames(CompiledGraph compiled) =>
        compiled.Passes
            .Take(MaxTimedPasses)
            .Select(pass => pass.Name)
            .ToArray();

    private static void RecordPass(CompiledPass pass, int index, PassContext context)
    {
        var commands = context.Commands;
        var timed = index < MaxTimedPasses;
        IssueBarriers(commands, pass.Barriers, context.Resources);
        commands.BeginEvent(pass.Name);
        if (timed)
        {
            commands.WriteTimestamp(2 * index);
        }

        if (pass.Attachments is { } attachments)
        {
            commands.BeginRendering(CreateRenderingDesc(attachments, context.Resources));
        }

        pass.Execute(context);
        if (pass.Attachments is not null)
        {
            commands.EndRendering();
        }

        if (timed)
        {
            commands.WriteTimestamp((2 * index) + 1);
        }

        commands.EndEvent();
    }

    private static RenderingDesc CreateRenderingDesc(PassAttachments attachments, GraphResourceTable resources)
    {
        var colors = attachments.Colors
            .Select(color => new ColorAttachment(ResolveTexture(resources, color.Texture), color.Load, StoreOp.Store, color.ClearColor))
            .ToList();
        var depth = attachments.Depth is { } attachment
            ? new DepthAttachment(ResolveTexture(resources, attachment.Texture), attachment.Load, StoreOp.Store, attachment.ClearDepth, attachment.ReadOnly, attachment.Layer)
            : null;
        return new RenderingDesc(colors, new Rectangle(0, 0, attachments.Size.Width, attachments.Size.Height), depth);
    }

    private static void IssueBarriers(ICommandList commands, GraphBarriers barriers, GraphResourceTable resources)
    {
        if (barriers.Textures.Count == 0 && barriers.Buffers.Count == 0)
        {
            return;
        }

        var buffers = barriers.Buffers
            .Select(barrier => new BufferBarrier(
                resources.ResolveBuffer(new BufferRef(barrier.Buffer)),
                barrier.SyncBefore,
                barrier.SyncAfter,
                barrier.AccessBefore,
                barrier.AccessAfter))
            .ToArray();
        var textures = barriers.Textures
            .Select(barrier => new TextureBarrier(
                ResolveTexture(resources, barrier.Texture),
                barrier.SyncBefore,
                barrier.SyncAfter,
                barrier.AccessBefore,
                barrier.AccessAfter,
                barrier.LayoutBefore,
                barrier.LayoutAfter,
                barrier.Range,
                barrier.Discard))
            .ToArray();
        commands.Barrier([], buffers, textures);
    }

    private void ReadCompletedTimings()
    {
        var completed = _device.CompletedTimestamps;
        if (_pendingNames.Take(completed.FrameNumber) is { } names)
        {
            LastTimings = PassTimings.FromTimestamps(names, completed.Ticks, _device.Capabilities.TimestampPeriodNanoseconds);
        }
    }

    private GraphResourceTable BindResources(GraphDescription description, CompiledGraph compiled)
    {
        var resources = new GraphResourceTable(description);
        var sampled = FindSampledTextures(description);
        for (var index = 0; index < description.Textures.Count; index++)
        {
            if (description.Textures[index] is { Import: { } import } texture)
            {
                resources.SetTexture(index, import.Texture, sampled.Contains(index) ? ImportView(import.Texture, texture.Desc) : null);
            }
        }

        for (var index = 0; index < description.Buffers.Count; index++)
        {
            if (description.Buffers[index].Import is { } import)
            {
                resources.SetBuffer(index, import.Buffer);
            }
        }

        foreach (var transient in compiled.TransientTextures)
        {
            var handle = _textures.Acquire(new TransientKey<TextureDesc>(transient.Name, transient.Desc));
            resources.SetTexture(transient.Texture, handle, sampled.Contains(transient.Texture) ? TransientView(handle, transient.Desc) : null);
        }

        foreach (var transient in compiled.TransientBuffers)
        {
            resources.SetBuffer(transient.Buffer, _buffers.Acquire(new TransientKey<BufferDesc>(transient.Name, transient.Desc)));
        }

        return resources;
    }

    private BindlessIndex ImportView(TextureHandle texture, TextureDesc desc)
    {
        var view = _importViews.TryGetValue(texture, out var entry) ? entry.View : CreateView(texture, desc);
        _importViews[texture] = (view, _frame);
        return view;
    }

    private BindlessIndex TransientView(TextureHandle texture, TextureDesc desc)
    {
        if (!_transientViews.TryGetValue(texture, out var view))
        {
            view = CreateView(texture, desc);
            _transientViews[texture] = view;
        }

        return view;
    }

    private BindlessIndex CreateView(TextureHandle texture, TextureDesc desc) =>
        _device.CreateShaderResourceView(texture, CreateWholeViewDesc(desc));

    private void DestroyTexture(TextureHandle texture)
    {
        if (_transientViews.Remove(texture, out var view))
        {
            _device.Release(view);
        }

        _device.Release(texture);
    }

    private void RecordEndStates(CompiledGraph compiled, GraphResourceTable resources)
    {
        _textureEndStates.Clear();
        foreach (var end in compiled.TextureEndStates)
        {
            _textureEndStates[ResolveTexture(resources, end.Texture)] = end.State;
        }

        _bufferEndStates.Clear();
        foreach (var end in compiled.BufferEndStates)
        {
            _bufferEndStates[resources.ResolveBuffer(new BufferRef(end.Buffer))] = end.State;
        }
    }

    private void ReleaseStaleImportViews()
    {
        var stale = _importViews
            .Where(entry => _frame - entry.Value.LastFrame > MaxIdleFrames)
            .ToList();
        foreach (var entry in stale)
        {
            _device.Release(entry.Value.View);
            _importViews.Remove(entry.Key);
        }
    }
}

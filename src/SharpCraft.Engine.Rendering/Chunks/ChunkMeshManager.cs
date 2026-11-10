using Microsoft.Extensions.Logging;
using SharpCraft.Sdk.Jobs;
using System.Collections.Concurrent;

namespace SharpCraft.Engine.Rendering.Chunks;

public sealed partial class ChunkMeshManager(IWorld world, IChunk.UvResolver uvResolver, IJobScheduler jobs, ILogger<ChunkMeshManager> logger) : IJob
{
    private readonly ConcurrentQueue<IChunk> _dirtyChunks = new();
    private readonly ConcurrentDictionary<IChunk, bool> _processingChunks = new();
    private readonly ConcurrentQueue<IChunk> _completedChunks = new();

    public int ProcessingChunksCount => _processingChunks.Count;

    public void Enqueue(IChunk chunk)
    {
        if (_processingChunks.TryAdd(chunk, true))
        {
            _dirtyChunks.Enqueue(chunk);
            _ = jobs.Schedule(this);
        }
    }

    public bool TryGetCompleted(out IChunk? chunk)
    {
        return _completedChunks.TryDequeue(out chunk);
    }

    void IJob.Execute()
    {
        if (!_dirtyChunks.TryDequeue(out var chunk))
        {
            return;
        }

        try
        {
            // Validate chunk is still loaded before meshing
            if (!IsChunkLoaded(chunk))
            {
                return;
            }

            chunk.GenerateMesh(world, uvResolver);
            _completedChunks.Enqueue(chunk);
        }
        catch (Exception e)
        {
            LogMeshGenerationFailed(chunk, e);
        }
        finally
        {
            _processingChunks.TryRemove(chunk, out _);
        }
    }

    private bool IsChunkLoaded(IChunk chunk)
    {
        return world.GetLoadedChunks().Contains(chunk);
    }
}

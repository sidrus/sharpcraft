using System.Numerics;
using static SharpCraft.Engine.Rendering.SkyVisibility.OccupancyClipmapLayout;

namespace SharpCraft.Engine.Rendering.SkyVisibility;

/// <summary>
/// The camera-centered clipmap of sky-occluding cells, built from chunk occupancies. A level-L cell maps to mip L of a chunk occupancy.
/// </summary>
public sealed class OccupancyClipmap
{
    private const int WordsPerLayer = LevelSize * LevelSize / 32;

    private readonly uint[][] _levels = new uint[LevelCount][];
    private readonly GridPosition[] _origins = new GridPosition[LevelCount];
    private readonly int[] _tops = new int[LevelCount];
    private readonly bool[] _dirty = new bool[LevelCount];
    private readonly Dictionary<(int X, int Z), ChunkOccupancy> _chunks = [];

    /// <summary>
    /// Creates every level empty and dirty, centered on the world origin.
    /// </summary>
    public OccupancyClipmap()
    {
        for (var level = 0; level < LevelCount; level++)
        {
            _levels[level] = new uint[WordsPerLevel];
            _origins[level] = CalculateOrigin(level, Vector3.Zero);
            _dirty[level] = true;
        }
    }

    /// <summary>
    /// Each level's minimum corner in world blocks.
    /// </summary>
    public IReadOnlyList<GridPosition> Origins => _origins;

    /// <summary>
    /// Each level's world Y of the top face of its highest occupied cell, or 0 when the level is empty.
    /// </summary>
    public IReadOnlyList<int> Tops => _tops;

    /// <summary>
    /// Moves every level whose origin changes for <paramref name="cameraPosition"/> and rebuilds it from the stored chunks.
    /// </summary>
    public void Recenter(Vector3 cameraPosition)
    {
        for (var level = 0; level < LevelCount; level++)
        {
            var origin = CalculateOrigin(level, cameraPosition);
            if (origin == _origins[level])
            {
                continue;
            }

            _origins[level] = origin;
            Array.Clear(_levels[level]);
            foreach (var occupancy in _chunks.Values)
            {
                WriteChunkCells(level, occupancy);
            }

            _tops[level] = FindTop(level);
            _dirty[level] = true;
        }
    }

    /// <summary>
    /// Stores <paramref name="occupancy"/>, replacing the chunk's earlier one, and rewrites its cells in every level.
    /// </summary>
    public void SetChunk(ChunkOccupancy occupancy)
    {
        _chunks[(occupancy.X, occupancy.Z)] = occupancy;
        WriteChunk(occupancy);
    }

    /// <summary>
    /// Forgets every stored chunk not in <paramref name="loadedChunks"/> and clears its cells.
    /// </summary>
    public void Retain(IEnumerable<IChunk> loadedChunks)
    {
        var loaded = loadedChunks
            .Select(chunk => (chunk.X, chunk.Z))
            .ToHashSet();
        var unloaded = _chunks.Keys
            .Where(key => !loaded.Contains(key))
            .ToList();
        foreach (var key in unloaded)
        {
            _chunks.Remove(key);
            WriteChunk(ChunkOccupancy.CreateEmpty(key.X, key.Z));
        }
    }

    /// <summary>
    /// Returns the bits of <paramref name="level"/>, with cell (x, y, z) at <see cref="OccupancyClipmapLayout.FindBitIndex"/>.
    /// </summary>
    public ReadOnlySpan<uint> ReadLevel(int level) => _levels[level];

    /// <summary>
    /// Returns the ascending indices of the levels whose words, origin, or top changed since the last call, and clears them.
    /// </summary>
    public IReadOnlyList<int> TakeDirtyLevels()
    {
        var dirty = new List<int>();
        for (var level = 0; level < LevelCount; level++)
        {
            if (_dirty[level])
            {
                dirty.Add(level);
                _dirty[level] = false;
            }
        }

        return dirty;
    }

    private void WriteChunk(ChunkOccupancy occupancy)
    {
        for (var level = 0; level < LevelCount; level++)
        {
            if (WriteChunkCells(level, occupancy))
            {
                _tops[level] = FindTop(level);
                _dirty[level] = true;
            }
        }
    }

    private bool WriteChunkCells(int level, ChunkOccupancy occupancy)
    {
        var cellSize = CalculateCellSize(level);
        var mipSize = ChunkSize >> level;
        var mipHeight = WorldHeight >> level;
        var origin = _origins[level];
        var baseX = ((occupancy.X * ChunkSize) - origin.X) / cellSize;
        var baseY = -origin.Y / cellSize;
        var baseZ = ((occupancy.Z * ChunkSize) - origin.Z) / cellSize;
        var mip = occupancy.ReadMip(level);
        var words = _levels[level];
        var changed = false;
        for (var y = Math.Max(0, -baseY); y < Math.Min(mipHeight, LevelSize - baseY); y++)
        {
            for (var z = Math.Max(0, -baseZ); z < Math.Min(mipSize, LevelSize - baseZ); z++)
            {
                for (var x = Math.Max(0, -baseX); x < Math.Min(mipSize, LevelSize - baseX); x++)
                {
                    var source = (((y * mipSize) + z) * mipSize) + x;
                    var occupied = (mip[source >> 5] >> (source & 31)) & 1u;
                    var target = FindBitIndex(baseX + x, baseY + y, baseZ + z);
                    var word = words[target >> 5];
                    var updated = (word & ~(1u << (target & 31))) | (occupied << (target & 31));
                    changed |= updated != word;
                    words[target >> 5] = updated;
                }
            }
        }

        return changed;
    }

    private int FindTop(int level)
    {
        var words = _levels[level].AsSpan();
        for (var y = LevelSize - 1; y >= 0; y--)
        {
            if (words.Slice(y * WordsPerLayer, WordsPerLayer).ContainsAnyExcept(0u))
            {
                return _origins[level].Y + ((y + 1) * CalculateCellSize(level));
            }
        }

        return 0;
    }
}

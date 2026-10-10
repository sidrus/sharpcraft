using static SharpCraft.Engine.Rendering.SkyVisibility.OccupancyClipmapLayout;

namespace SharpCraft.Engine.Rendering.SkyVisibility;

/// <summary>
/// One chunk's sky-occluding blocks as bit mips. Mip m has cells of 2^m blocks per axis, and cell (x, y, z) of a mip with
/// dimensions (sizeX, sizeY, sizeZ) is bit (y * sizeZ + z) * sizeX + x.
/// </summary>
public sealed class ChunkOccupancy
{
    /// <summary>
    /// The number of mips.
    /// </summary>
    public const int MipCount = 3;

    private readonly uint[][] _mips;

    private ChunkOccupancy(int x, int z, uint[][] mips)
    {
        X = x;
        Z = z;
        _mips = mips;
    }

    /// <summary>
    /// The chunk's X coordinate in chunks.
    /// </summary>
    public int X { get; }

    /// <summary>
    /// The chunk's Z coordinate in chunks.
    /// </summary>
    public int Z { get; }

    /// <summary>
    /// Reads every block of <paramref name="chunk"/> and builds its mips. A block occludes when it is not air and is not transparent.
    /// </summary>
    public static ChunkOccupancy Build(IChunk chunk)
    {
        var mips = new uint[MipCount][];
        mips[0] = ReadBlocks(chunk);
        for (var mip = 1; mip < MipCount; mip++)
        {
            mips[mip] = ReduceMip(mips[mip - 1], mip);
        }

        return new ChunkOccupancy(chunk.X, chunk.Z, mips);
    }

    /// <summary>
    /// Builds an occupancy with no occupied cell for the chunk at (<paramref name="x"/>, <paramref name="z"/>).
    /// </summary>
    internal static ChunkOccupancy CreateEmpty(int x, int z)
    {
        var mips = new uint[MipCount][];
        for (var mip = 0; mip < MipCount; mip++)
        {
            mips[mip] = new uint[CalculateWordCount(mip)];
        }

        return new ChunkOccupancy(x, z, mips);
    }

    /// <summary>
    /// Returns the bits of <paramref name="mip"/>.
    /// </summary>
    public ReadOnlySpan<uint> ReadMip(int mip) => _mips[mip];

    private static uint[] ReadBlocks(IChunk chunk)
    {
        var words = new uint[CalculateWordCount(0)];
        for (var y = 0; y < WorldHeight; y++)
        {
            for (var z = 0; z < ChunkSize; z++)
            {
                for (var x = 0; x < ChunkSize; x++)
                {
                    var block = chunk.GetBlock(x, y, z);
                    if (!block.IsAir && !block.IsTransparent)
                    {
                        SetBit(words, (((y * ChunkSize) + z) * ChunkSize) + x);
                    }
                }
            }
        }

        return words;
    }

    private static uint[] ReduceMip(uint[] finer, int mip)
    {
        var size = ChunkSize >> mip;
        var height = WorldHeight >> mip;
        var finerSize = size * 2;
        var words = new uint[CalculateWordCount(mip)];
        for (var y = 0; y < height; y++)
        {
            for (var z = 0; z < size; z++)
            {
                for (var x = 0; x < size; x++)
                {
                    if (HasOccupiedChild(finer, finerSize, new GridPosition(x * 2, y * 2, z * 2)))
                    {
                        SetBit(words, (((y * size) + z) * size) + x);
                    }
                }
            }
        }

        return words;
    }

    private static bool HasOccupiedChild(uint[] finer, int finerSize, GridPosition corner)
    {
        for (var dy = 0; dy < 2; dy++)
        {
            for (var dz = 0; dz < 2; dz++)
            {
                for (var dx = 0; dx < 2; dx++)
                {
                    var bit = ((((corner.Y + dy) * finerSize) + corner.Z + dz) * finerSize) + corner.X + dx;
                    if ((finer[bit >> 5] & (1u << (bit & 31))) != 0)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static void SetBit(uint[] words, int bit) => words[bit >> 5] |= 1u << (bit & 31);

    private static int CalculateWordCount(int mip) => (ChunkSize >> mip) * (WorldHeight >> mip) * (ChunkSize >> mip) / 32;
}

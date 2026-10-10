using System.Runtime.InteropServices;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The bits of a three-level occupancy clipmap in the layout <c>Common/SkyVisibility.hlsli</c> reads.
/// </summary>
public sealed class OccupancyClipmapWords
{
    /// <summary>
    /// The cells along each axis of a level.
    /// </summary>
    public const int LevelSize = 64;

    /// <summary>
    /// The number of levels.
    /// </summary>
    public const int LevelCount = 3;

    private const int WordsPerLevel = LevelSize * LevelSize * LevelSize / 32;
    private const int UploadAlignment = 16;

    private readonly uint[] _words = new uint[LevelCount * WordsPerLevel];

    /// <summary>
    /// Marks cell (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) of <paramref name="level"/> occupied.
    /// </summary>
    public void SetCell(int level, int x, int y, int z)
    {
        var bitIndex = (((y * LevelSize) + z) * LevelSize) + x;
        _words[(level * WordsPerLevel) + (bitIndex >> 5)] |= 1u << (bitIndex & 31);
    }

    /// <summary>
    /// Copies the words into a device-local buffer through the upload ring in a frame of its own and returns it as a raw shader resource.
    /// </summary>
    public OccupancyBuffer Upload(IGpuDevice device)
    {
        var bytes = MemoryMarshal.AsBytes(_words.AsSpan());
        var buffer = device.CreateBuffer(new BufferDesc(bytes.Length, 0, BufferUsage.ShaderResource | BufferUsage.CopyDest, MemoryKind.DeviceLocal), "Occupancy clipmap");

        var commands = device.BeginFrame();
        var upload = device.AllocateUpload(bytes.Length, UploadAlignment);
        bytes.CopyTo(upload.Span);
        commands.CopyBuffer(upload.Buffer, upload.Offset, buffer, 0, bytes.Length);
        commands.Barrier(
            [],
            [new BufferBarrier(buffer, BarrierSync.Copy, BarrierSync.ComputeShading, BarrierAccess.CopyDest, BarrierAccess.ShaderResource)],
            []);
        device.EndFrame(commands);

        var view = device.CreateShaderResourceView(buffer, new BufferViewDesc(BufferViewKind.Raw, 0, bytes.Length));
        return new OccupancyBuffer(device, buffer, view);
    }
}

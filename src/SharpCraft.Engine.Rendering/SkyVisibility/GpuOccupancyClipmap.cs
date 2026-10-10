using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rhi;
using static SharpCraft.Engine.Rendering.SkyVisibility.OccupancyClipmapLayout;

namespace SharpCraft.Engine.Rendering.SkyVisibility;

/// <summary>
/// The GPU copy of an <see cref="OccupancyClipmap"/>, with level L in the 32 KB that start at byte L * 32768 of one raw buffer.
/// </summary>
public sealed class GpuOccupancyClipmap : IDisposable
{
    private const int UploadAlignment = 16;

    private readonly IGpuDevice _device;

    /// <summary>
    /// Creates the buffer and its raw view on <paramref name="device"/>.
    /// </summary>
    public GpuOccupancyClipmap(IGpuDevice device)
    {
        _device = device;
        Buffer = device.CreateBuffer(Desc, "Occupancy clipmap");
        View = device.CreateShaderResourceView(Buffer, new BufferViewDesc(BufferViewKind.Raw, 0, Desc.Size));
    }

    /// <summary>
    /// The description of <see cref="Buffer"/>.
    /// </summary>
    public BufferDesc Desc { get; } = new(LevelCount * BytesPerLevel, 0, BufferUsage.ShaderResource | BufferUsage.CopyDest, MemoryKind.DeviceLocal);

    /// <summary>
    /// The device-local buffer holding every level.
    /// </summary>
    public BufferHandle Buffer { get; }

    /// <summary>
    /// The raw shader-resource view of <see cref="Buffer"/>.
    /// </summary>
    public BindlessIndex View { get; }

    /// <summary>
    /// Stages the words of every level of <paramref name="clipmap"/> that changed since the previous call.
    /// Must be called between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    /// <returns>The staged levels, or <see langword="null"/> when no level changed.</returns>
    public OccupancyUpload? Stage(OccupancyClipmap clipmap)
    {
        var dirty = clipmap.TakeDirtyLevels();
        if (dirty.Count == 0)
        {
            return null;
        }

        var levels = new List<(int Level, UploadAllocation Words)>(dirty.Count);
        foreach (var level in dirty)
        {
            var words = _device.AllocateUpload(BytesPerLevel, UploadAlignment);
            MemoryMarshal.AsBytes(clipmap.ReadLevel(level)).CopyTo(words.Span);
            levels.Add((level, words));
        }

        return new OccupancyUpload(Buffer, levels);
    }

    /// <summary>
    /// Returns the lighting inputs that trace this buffer with the origins and tops of <paramref name="clipmap"/>.
    /// </summary>
    public OccupancyLighting CreateLighting(OccupancyClipmap clipmap) =>
        new(View, [.. clipmap.Origins.Zip(clipmap.Tops, (origin, top) => new Vector4(origin.X, origin.Y, origin.Z, top))]);

    /// <summary>
    /// Releases the view and the buffer through the device's release queue.
    /// </summary>
    public void Dispose()
    {
        _device.Release(View);
        _device.Release(Buffer);
    }
}

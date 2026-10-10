using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// The block albedo, LabPBR normal, and LabPBR specular texture arrays in sampled GPU textures.
/// </summary>
public sealed class GpuBlockTextures
{
    private readonly IGpuDevice _device;
    private readonly UploadedTexture[] _arrays;

    private GpuBlockTextures(IGpuDevice device, UploadedTexture albedo, UploadedTexture normal, UploadedTexture specular)
    {
        _device = device;
        _arrays = [albedo, normal, specular];
        Materials = new TerrainMaterials(albedo.View, normal.View, specular.View);
    }

    /// <summary>
    /// The array views terrain shading reads.
    /// </summary>
    public TerrainMaterials Materials { get; }

    /// <summary>
    /// Records the upload of the albedo array as <see cref="Format.Rgba8UnormSrgb"/> and the normal and specular arrays as
    /// <see cref="Format.Rgba8Unorm"/> into a frame's command list.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>, outside a rendering scope.
    /// </summary>
    public static GpuBlockTextures Upload(ICommandList commands, IGpuDevice device, BlockTextureArrays arrays)
    {
        var uploader = new TextureArrayUploader(device);
        return new GpuBlockTextures(
            device,
            uploader.Upload(commands, arrays.Albedo, Format.Rgba8UnormSrgb, "Block albedo"),
            uploader.Upload(commands, arrays.Normal, Format.Rgba8Unorm, "Block normals"),
            uploader.Upload(commands, arrays.Specular, Format.Rgba8Unorm, "Block specular"));
    }

    /// <summary>
    /// Releases every array's texture and view through the device's release queue.
    /// </summary>
    public void Release()
    {
        foreach (var array in _arrays)
        {
            _device.Release(array.View);
            _device.Release(array.Texture);
        }
    }
}

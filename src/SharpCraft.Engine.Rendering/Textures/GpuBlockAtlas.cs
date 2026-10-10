using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// The terrain layers of a <see cref="PackedAtlas"/> in sampled GPU textures.
/// </summary>
public sealed class GpuBlockAtlas
{
    private readonly IGpuDevice _device;
    private readonly IReadOnlyList<UploadedTexture> _layers;

    private GpuBlockAtlas(IGpuDevice device, IReadOnlyList<UploadedTexture> layers)
    {
        _device = device;
        _layers = layers;
        Materials = new TerrainMaterials(layers[0].View, layers[1].View, layers[2].View, layers[3].View, layers[4].View);
    }

    /// <summary>
    /// The sampled views terrain shading reads.
    /// </summary>
    public TerrainMaterials Materials { get; }

    /// <summary>
    /// Records the upload of the albedo layer as <see cref="Format.Rgba8UnormSrgb"/> and the normal, ambient occlusion,
    /// metallic, and roughness layers as <see cref="Format.Rgba8Unorm"/> into a frame's command list.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>, outside a rendering scope.
    /// </summary>
    public static GpuBlockAtlas Upload(ICommandList commands, IGpuDevice device, PackedAtlas atlas)
    {
        var uploader = new TextureUploader(device);
        UploadedTexture[] layers =
        [
            uploader.Upload(commands, new RgbaImage(atlas.Width, atlas.Height, atlas.Diffuse), Format.Rgba8UnormSrgb),
            uploader.Upload(commands, new RgbaImage(atlas.Width, atlas.Height, atlas.Normal)),
            uploader.Upload(commands, new RgbaImage(atlas.Width, atlas.Height, atlas.Ao)),
            uploader.Upload(commands, new RgbaImage(atlas.Width, atlas.Height, atlas.Metallic)),
            uploader.Upload(commands, new RgbaImage(atlas.Width, atlas.Height, atlas.Roughness))
        ];
        return new GpuBlockAtlas(device, layers);
    }

    /// <summary>
    /// Releases every layer's texture and view through the device's release queue.
    /// </summary>
    public void Release()
    {
        foreach (var layer in _layers)
        {
            _device.Release(layer.View);
            _device.Release(layer.Texture);
        }
    }
}

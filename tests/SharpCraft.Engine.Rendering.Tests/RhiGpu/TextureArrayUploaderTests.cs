using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class TextureArrayUploaderTests(GpuDeviceFixture fixture)
{
    private const int Size = 8;
    private const int LayerCount = 3;
    private const int MipCount = 4;
    private const int GroupSize = 8;
    private const int TexelBytes = 4;
    private const float UnormTolerance = 1f / 255f;
    private const float SrgbTolerance = 1f / 255f;
    private const int OversizedSize = 256;
    private const int OversizedLayerCount = 260;

    private static readonly ShaderManifestEntry _loadArrayTexel = new("load_array_texel_cs", "LoadArrayTexel.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Upload_WhenTheArrayIsUnorm_ShouldStoreEveryTexelOfEveryLayerAndMip(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var data = CreateArray();

        var texels = UploadAndLoad(device, data, Format.Rgba8Unorm);

        texels.ShouldBeApproximately(DecodeTexels(data, channel => channel / 255f), UnormTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Upload_WhenTheArrayIsSrgb_ShouldLoadTheDecodedTexelsOfEveryLayerAndMip(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var data = CreateArray();

        var texels = UploadAndLoad(device, data, Format.Rgba8UnormSrgb);

        texels.ShouldBeApproximately(DecodeTexels(data, DecodeSrgb), SrgbTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Upload_WhenTheArrayExceedsTheUploadSlice_ShouldStoreTheFirstAndLastLayers(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var data = new TextureArrayData(OversizedSize, OversizedLayerCount, [_faker.Random.Bytes(OversizedSize * OversizedSize * TexelBytes * OversizedLayerCount)]);
        var layerBytes = OversizedSize * OversizedSize * TexelBytes;
        int[] layers = [0, OversizedLayerCount - 1];

        var texels = UploadAndLoad(device, data, Format.Rgba8Unorm, layers);

        var expected = new TextureArrayData(OversizedSize, layers.Length, [[.. layers.SelectMany(layer => data.Mips[0].Skip(layer * layerBytes).Take(layerBytes))]]);
        texels.ShouldBeApproximately(DecodeTexels(expected, channel => channel / 255f), UnormTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static Vector4[] UploadAndLoad(IGpuDevice device, TextureArrayData data, Format format) =>
        UploadAndLoad(device, data, format, [.. Enumerable.Range(0, data.LayerCount)]);

    private static Vector4[] UploadAndLoad(IGpuDevice device, TextureArrayData data, Format format, IReadOnlyList<int> layers)
    {
        var uploaded = new TextureArrayUploader(device).Upload(data, format, nameof(TextureArrayUploaderTests));

        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(new GpuProbe(device).CompileShader(_loadArrayTexel)), _loadArrayTexel.Name);
        var texelCount = data.Mips.Sum(mip => mip.Length) / TexelBytes / data.LayerCount * layers.Count;

        var texels = new StorageBufferReadback(device).Read(texelCount, (frame, output) =>
        {
            frame.Barrier(
                [],
                [],
                [
                    new TextureBarrier(
                        uploaded.Texture,
                        BarrierSync.PixelShading,
                        BarrierSync.ComputeShading,
                        BarrierAccess.ShaderResource,
                        BarrierAccess.ShaderResource,
                        TextureLayout.ShaderResource,
                        TextureLayout.ShaderResource,
                        new SubresourceRange(0, data.Mips.Count, 0, data.LayerCount),
                        Discard: false)
                ]);
            frame.SetPipeline(pipeline);
            var firstTexel = 0;
            for (var mip = 0; mip < data.Mips.Count; mip++)
            {
                var size = Math.Max(data.Size >> mip, 1);
                foreach (var layer in layers)
                {
                    frame.PushConstants(new LoadArrayTexelConstants(uploaded.View.Value, output.Value, (uint)layer, (uint)mip, (uint)size, (uint)firstTexel));
                    frame.Dispatch(ComputeGroups.Count(size, GroupSize), ComputeGroups.Count(size, GroupSize), 1);
                    firstTexel += size * size;
                }
            }
        });
        device.Release(pipeline);
        device.Release(uploaded.View);
        device.Release(uploaded.Texture);
        return texels;
    }

    private static List<Vector4> DecodeTexels(TextureArrayData data, Func<byte, float> decodeColor) =>
        data.Mips
            .SelectMany(mip => mip.Chunk(TexelBytes))
            .Select(texel => new Vector4(decodeColor(texel[0]), decodeColor(texel[1]), decodeColor(texel[2]), texel[3] / 255f))
            .ToList();

    private static float DecodeSrgb(byte channel)
    {
        var encoded = channel / 255.0;
        return (float)(encoded <= 0.04045 ? encoded / 12.92 : Math.Pow((encoded + 0.055) / 1.055, 2.4));
    }

    private TextureArrayData CreateArray() =>
        new(
            Size,
            LayerCount,
            Enumerable.Range(0, MipCount)
                .Select(mip => _faker.Random.Bytes(Math.Max(Size >> mip, 1) * Math.Max(Size >> mip, 1) * TexelBytes * LayerCount))
                .ToList());
}

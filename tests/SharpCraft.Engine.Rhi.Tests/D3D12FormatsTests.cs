using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi.D3D12;
using DxgiFormat = Vortice.DXGI.Format;

namespace SharpCraft.Engine.Rhi.Tests;

public class D3D12FormatsTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void ToResource_WhenTheTextureIsADepthAttachment_ShouldReturnR32Typeless()
    {
        var desc = CreateDesc(Format.D32Float, TextureUsage.DepthStencil | _faker.PickRandom(TextureUsage.None, TextureUsage.ShaderResource, TextureUsage.CopySource));

        var format = D3D12Formats.ToResource(desc);

        format.Should().Be(DxgiFormat.R32_Typeless);
    }

    [Fact]
    public void ToResource_WhenAD32FloatTextureIsNotADepthAttachment_ShouldReturnR32Float()
    {
        var desc = CreateDesc(Format.D32Float, _faker.PickRandom(TextureUsage.ShaderResource, TextureUsage.ShaderResource | TextureUsage.CopyDest));

        var format = D3D12Formats.ToResource(desc);

        format.Should().Be(DxgiFormat.R32_Float);
    }

    private TextureDesc CreateDesc(Format format, TextureUsage usage) =>
        new(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), 1, format, usage);
}

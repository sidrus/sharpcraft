using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Support;

public class ProbeTextureTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void TransitionTo_WhenTheTextureIsNew_ShouldDiscardFromUndefinedOverEveryMipAndLayer()
    {
        var texture = CreateTexture();

        var barrier = texture.TransitionTo(TextureState.CopyDest);

        barrier.Should().Be(new TextureBarrier(
            texture.Handle,
            BarrierSync.None,
            BarrierSync.Copy,
            BarrierAccess.NoAccess,
            BarrierAccess.CopyDest,
            TextureLayout.Undefined,
            TextureLayout.CopyDest,
            new SubresourceRange(0, texture.Desc.MipLevels, 0, texture.Desc.ArrayLayers),
            true));
    }

    [Fact]
    public void TransitionTo_WhenTheTextureWasTransitioned_ShouldStartFromThePreviousStateAndKeepTheContents()
    {
        var texture = CreateTexture();
        texture.TransitionTo(TextureState.ComputeWrite);

        var barrier = texture.TransitionTo(TextureState.CopySource);

        barrier.Should().Be(new TextureBarrier(
            texture.Handle,
            BarrierSync.ComputeShading,
            BarrierSync.Copy,
            BarrierAccess.UnorderedAccess,
            BarrierAccess.CopySource,
            TextureLayout.UnorderedAccess,
            TextureLayout.CopySource,
            new SubresourceRange(0, texture.Desc.MipLevels, 0, texture.Desc.ArrayLayers),
            false));
    }

    private ProbeTexture CreateTexture() => new(
        new TextureHandle(_faker.Random.UInt(), _faker.Random.UInt(1)),
        new TextureDesc(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), _faker.Random.Int(1, 6), _faker.PickRandom(Format.Rgba8Unorm, Format.Rgba32Float), TextureUsage.CopySource, TextureDimension.Texture2D, _faker.Random.Int(2, 8)));
}

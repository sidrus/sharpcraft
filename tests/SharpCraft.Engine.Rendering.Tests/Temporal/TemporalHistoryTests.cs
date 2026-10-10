using System.Numerics;
using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Engine.Rendering.Temporal;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Temporal;

public class TemporalHistoryTests
{
    private readonly Faker _faker = new();
    private readonly IGpuDevice _device = Substitute.For<IGpuDevice>();
    private uint _nextTexture;

    public TemporalHistoryTests() =>
        _device
            .CreateTexture(Arg.Any<TextureDesc>(), Arg.Any<string>())
            .Returns(_ => new TextureHandle(++_nextTexture, 1));

    [Fact]
    public void Prepare_ForTheFirstTime_ShouldCreateTwoHistoryTexturesAtTheSizeWithNoValidHistory()
    {
        var size = CreateSize();
        using var history = new TemporalHistory(_device);

        history.Prepare(size);

        history.Desc.Should().Be(new TextureDesc(size.Width, size.Height, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource));
        history.ReadTexture.Should().NotBe(history.WriteTexture);
        history.State.Should().Be(TemporalHistoryState.Empty);
    }

    [Fact]
    public void Advance_AfterAResolve_ShouldSwapTheTexturesAndRecordTheViewProjection()
    {
        var viewProjection = CreateMatrix();
        using var history = new TemporalHistory(_device);
        history.Prepare(CreateSize());
        var read = history.ReadTexture;
        var written = history.WriteTexture;

        history.Advance(viewProjection);

        new[] { history.ReadTexture, history.WriteTexture }.Should().Equal(written, read);
        history.PreviousViewProjection.Should().Be(viewProjection);
        history.State.Should().Be(TemporalHistoryState.Resolved);
    }

    [Fact]
    public void Invalidate_AfterAResolve_ShouldEmptyTheHistoryAndKeepTheTextures()
    {
        using var history = new TemporalHistory(_device);
        history.Prepare(CreateSize());
        history.Advance(CreateMatrix());
        var textures = new[] { history.ReadTexture, history.WriteTexture };

        history.Invalidate();

        new[] { history.ReadTexture, history.WriteTexture }.Should().Equal(textures);
        history.State.Should().Be(TemporalHistoryState.Empty);
    }

    [Fact]
    public void Prepare_AtTheSameSize_ShouldKeepTheTexturesAndTheHistory()
    {
        var size = CreateSize();
        using var history = new TemporalHistory(_device);
        history.Prepare(size);
        history.Advance(CreateMatrix());
        var textures = new[] { history.ReadTexture, history.WriteTexture };

        history.Prepare(size);

        new[] { history.ReadTexture, history.WriteTexture }.Should().Equal(textures);
        history.State.Should().Be(TemporalHistoryState.Resolved);
    }

    [Fact]
    public void Prepare_AtANewSize_ShouldReplaceBothTexturesAndInvalidateTheHistory()
    {
        var size = CreateSize();
        var newSize = size with { Width = size.Width + _faker.Random.Int(1, 64) };
        using var history = new TemporalHistory(_device);
        history.Prepare(size);
        history.Advance(CreateMatrix());
        var replaced = new[] { history.ReadTexture, history.WriteTexture };

        history.Prepare(newSize);

        _device.Received(1).Release(replaced[0]);
        _device.Received(1).Release(replaced[1]);
        new[] { history.ReadTexture, history.WriteTexture }.Should().NotIntersectWith(replaced);
        history.Desc.Width.Should().Be(newSize.Width);
        history.State.Should().Be(TemporalHistoryState.Empty);
    }

    private Extent2D CreateSize() => new(_faker.Random.Int(1, 3840), _faker.Random.Int(1, 2160));

    private Matrix4x4 CreateMatrix() =>
        new(
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float(),
            _faker.Random.Float());
}

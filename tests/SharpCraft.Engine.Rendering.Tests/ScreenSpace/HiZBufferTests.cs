using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Engine.Rendering.ScreenSpace;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.ScreenSpace;

public class HiZBufferTests
{
    private readonly Faker _faker = new();
    private readonly IGpuDevice _device = Substitute.For<IGpuDevice>();
    private readonly List<(TextureHandle Texture, TextureViewDesc View)> _views = [];
    private uint _nextTexture;
    private uint _nextView;

    public HiZBufferTests()
    {
        _device
            .CreateTexture(Arg.Any<TextureDesc>(), Arg.Any<string>())
            .Returns(_ => new TextureHandle(++_nextTexture, 1));
        _device
            .CreateUnorderedAccessView(Arg.Any<TextureHandle>(), Arg.Any<TextureViewDesc>())
            .Returns(call =>
            {
                _views.Add((call.ArgAt<TextureHandle>(0), call.ArgAt<TextureViewDesc>(1)));
                return new BindlessIndex(++_nextView);
            });
    }

    [Fact]
    public void Prepare_ForTheFirstTime_ShouldCreateAnR32FloatTextureWithTheFullMipChain()
    {
        var size = CreateSize();
        var mipCount = HiZPyramid.CalculateMipCount(size);
        using var buffer = new HiZBuffer(_device);

        buffer.Prepare(size);

        buffer.Desc.Should().Be(new TextureDesc(size.Width, size.Height, mipCount, Format.R32Float, TextureUsage.ShaderResource | TextureUsage.UnorderedAccess));
        buffer.MipCount.Should().Be(mipCount);
    }

    [Fact]
    public void Prepare_ForTheFirstTime_ShouldCreateOneUnorderedAccessViewPerMipOfTheTexture()
    {
        var size = CreateSize();
        var expected = Enumerable.Range(0, HiZPyramid.CalculateMipCount(size))
            .Select(mip => new TextureViewDesc(Format.R32Float, mip, 1))
            .ToList();
        using var buffer = new HiZBuffer(_device);

        buffer.Prepare(size);

        _views.Select(view => view.View).Should().Equal(expected);
        _views.Select(view => view.Texture).Should().AllBeEquivalentTo(buffer.Texture);
        buffer.MipViews.Should().Equal(Enumerable.Range(1, expected.Count).Select(index => new BindlessIndex((uint)index)));
    }

    [Fact]
    public void Prepare_AtTheSameSize_ShouldKeepTheTextureAndTheViews()
    {
        var size = CreateSize();
        using var buffer = new HiZBuffer(_device);
        buffer.Prepare(size);
        var texture = buffer.Texture;
        var views = buffer.MipViews.ToList();

        buffer.Prepare(size);

        buffer.Texture.Should().Be(texture);
        buffer.MipViews.Should().Equal(views);
        _views.Should().HaveCount(views.Count);
    }

    [Fact]
    public void Prepare_AtANewSize_ShouldReplaceTheTextureAndTheViews()
    {
        var size = CreateSize();
        var newSize = size with { Width = size.Width + _faker.Random.Int(1, 4096) };
        using var buffer = new HiZBuffer(_device);
        buffer.Prepare(size);
        var replacedTexture = buffer.Texture;
        var replacedViews = buffer.MipViews.ToList();

        buffer.Prepare(newSize);

        _device.Received(1).Release(replacedTexture);
        foreach (var view in replacedViews)
        {
            _device.Received(1).Release(view);
        }

        buffer.Texture.Should().NotBe(replacedTexture);
        buffer.MipViews.Should().NotIntersectWith(replacedViews);
        buffer.Desc.Width.Should().Be(newSize.Width);
        buffer.MipCount.Should().Be(HiZPyramid.CalculateMipCount(newSize));
    }

    [Fact]
    public void Dispose_AfterPrepare_ShouldReleaseTheTextureAndEveryView()
    {
        var buffer = new HiZBuffer(_device);
        buffer.Prepare(CreateSize());
        var texture = buffer.Texture;
        var views = buffer.MipViews.ToList();

        buffer.Dispose();

        _device.Received(1).Release(texture);
        foreach (var view in views)
        {
            _device.Received(1).Release(view);
        }
    }

    [Fact]
    public void Texture_BeforePrepare_ShouldThrowInvalidOperationException()
    {
        using var buffer = new HiZBuffer(_device);

        var read = () => buffer.Texture;

        read.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Desc_BeforePrepare_ShouldThrowInvalidOperationException()
    {
        using var buffer = new HiZBuffer(_device);

        var read = () => buffer.Desc;

        read.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MipCount_BeforePrepare_ShouldThrowInvalidOperationException()
    {
        using var buffer = new HiZBuffer(_device);

        var read = () => buffer.MipCount;

        read.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MipViews_BeforePrepare_ShouldThrowInvalidOperationException()
    {
        using var buffer = new HiZBuffer(_device);

        var read = () => buffer.MipViews;

        read.Should().Throw<InvalidOperationException>();
    }

    private Extent2D CreateSize() => new(_faker.Random.Int(1, 3840), _faker.Random.Int(1, 2160));
}

using AwesomeAssertions;
using Bogus;
using SharpCraft.Client.Rendering;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Client.Tests.Rendering;

public class BackBufferTransitionsTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void ToRenderTarget_OnFirstUseOfImage_ShouldDiscardFromUndefined()
    {
        var image = NextImage();
        var transitions = new BackBufferTransitions();

        var barrier = transitions.ToRenderTarget(image);

        barrier.Should().Be(ExpectedBarrier(image, TextureLayout.Undefined, discard: true));
    }

    [Fact]
    public void ToRenderTarget_OnLaterUseOfImage_ShouldTransitionFromPresent()
    {
        var image = NextImage();
        var transitions = new BackBufferTransitions();
        transitions.ToRenderTarget(image);

        var barrier = transitions.ToRenderTarget(image);

        barrier.Should().Be(ExpectedBarrier(image, TextureLayout.Present, discard: false));
    }

    [Fact]
    public void ToRenderTarget_OnFirstUseOfAnotherImage_ShouldDiscardFromUndefined()
    {
        var first = NextImage();
        var second = first with { Generation = first.Generation + 1 };
        var transitions = new BackBufferTransitions();
        transitions.ToRenderTarget(first);

        var barrier = transitions.ToRenderTarget(second);

        barrier.Should().Be(ExpectedBarrier(second, TextureLayout.Undefined, discard: true));
    }

    private TextureHandle NextImage() => new(_faker.Random.UInt(0, 1024), _faker.Random.UInt(1, 1024));

    private static TextureBarrier ExpectedBarrier(TextureHandle image, TextureLayout layoutBefore, bool discard) => new(
        image,
        BarrierSync.RenderTarget,
        BarrierSync.RenderTarget,
        BarrierAccess.NoAccess,
        BarrierAccess.RenderTarget,
        layoutBefore,
        TextureLayout.RenderTarget,
        new SubresourceRange(0, 1),
        discard);
}

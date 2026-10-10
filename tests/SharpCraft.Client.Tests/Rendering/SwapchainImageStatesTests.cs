using AwesomeAssertions;
using Bogus;
using SharpCraft.Client.Rendering;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Client.Tests.Rendering;

public class SwapchainImageStatesTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void ResolveInitialState_OnFirstUseOfImage_ShouldStartUndefined()
    {
        var image = NextImage();
        var states = new SwapchainImageStates();

        var initial = states.ResolveInitialState(image);

        initial.Should().Be(new TextureAccess(BarrierSync.RenderTarget, BarrierAccess.NoAccess, TextureLayout.Undefined));
    }

    [Fact]
    public void ResolveInitialState_OnLaterUseOfImage_ShouldStartPresented()
    {
        var image = NextImage();
        var states = new SwapchainImageStates();
        states.ResolveInitialState(image);

        var initial = states.ResolveInitialState(image);

        initial.Should().Be(new TextureAccess(BarrierSync.RenderTarget, BarrierAccess.NoAccess, TextureLayout.Present));
    }

    [Fact]
    public void ResolveInitialState_OnFirstUseOfAnotherImage_ShouldStartUndefined()
    {
        var first = NextImage();
        var second = first with { Generation = first.Generation + 1 };
        var states = new SwapchainImageStates();
        states.ResolveInitialState(first);

        var initial = states.ResolveInitialState(second);

        initial.Should().Be(new TextureAccess(BarrierSync.RenderTarget, BarrierAccess.NoAccess, TextureLayout.Undefined));
    }

    private TextureHandle NextImage() => new(_faker.Random.UInt(0, 1024), _faker.Random.UInt(1, 1024));
}

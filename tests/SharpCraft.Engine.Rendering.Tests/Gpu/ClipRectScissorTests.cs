using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

public class ClipRectScissorTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Convert_WhenClipExtendsPastTheFramebuffer_ShouldClampToTheFramebuffer()
    {
        var framebuffer = new Extent2D(_faker.Random.Int(800, 2000), _faker.Random.Int(600, 1200));
        var left = _faker.Random.Int(0, 400);
        var top = _faker.Random.Int(0, 300);
        var clip = new Vector4(left, top, framebuffer.Width + _faker.Random.Int(1, 500), framebuffer.Height + _faker.Random.Int(1, 500));

        var scissor = ClipRectScissor.Convert(clip, new ImGuiViewportTransform(Vector2.Zero, Vector2.One, framebuffer));

        scissor.Should().Be(new Rectangle(left, top, framebuffer.Width - left, framebuffer.Height - top));
    }

    [Fact]
    public void Convert_WhenClipStartsAboveTheOrigin_ShouldClampToZero()
    {
        var framebuffer = new Extent2D(_faker.Random.Int(800, 2000), _faker.Random.Int(600, 1200));
        var right = _faker.Random.Int(1, 800);
        var bottom = _faker.Random.Int(1, 600);
        var clip = new Vector4(-_faker.Random.Int(1, 500), -_faker.Random.Int(1, 500), right, bottom);

        var scissor = ClipRectScissor.Convert(clip, new ImGuiViewportTransform(Vector2.Zero, Vector2.One, framebuffer));

        scissor.Should().Be(new Rectangle(0, 0, right, bottom));
    }

    [Fact]
    public void Convert_WhenClipIsInverted_ShouldReturnAnEmptyRectangle()
    {
        var framebuffer = new Extent2D(_faker.Random.Int(800, 2000), _faker.Random.Int(600, 1200));
        var left = _faker.Random.Int(100, 500);
        var top = _faker.Random.Int(0, 300);
        var clip = new Vector4(left, top, left - _faker.Random.Int(1, 100), top + _faker.Random.Int(1, 300));

        var scissor = ClipRectScissor.Convert(clip, new ImGuiViewportTransform(Vector2.Zero, Vector2.One, framebuffer));

        scissor.Should().Be(new Rectangle(0, 0, 0, 0));
    }

    [Fact]
    public void Convert_WhenFramebufferScaleIsNotOne_ShouldScaleTheClip()
    {
        var framebuffer = new Extent2D(_faker.Random.Int(1600, 4000), _faker.Random.Int(1200, 2400));
        var display = new Vector2(_faker.Random.Int(-200, 200), _faker.Random.Int(-200, 200));
        var left = _faker.Random.Int(0, 200);
        var top = _faker.Random.Int(0, 200);
        var width = _faker.Random.Int(1, 300);
        var height = _faker.Random.Int(1, 300);
        var clip = new Vector4(display.X + left, display.Y + top, display.X + left + width, display.Y + top + height);

        var scissor = ClipRectScissor.Convert(clip, new ImGuiViewportTransform(display, new Vector2(2, 2), framebuffer));

        scissor.Should().Be(new Rectangle(left * 2, top * 2, width * 2, height * 2));
    }
}

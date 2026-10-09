using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.PostProcessing;
using Silk.NET.OpenGL;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

/// <summary>
/// Drives the shipped bloom pyramid, so the assertion is on the texture the output transform
/// actually receives rather than on a downsample shader read in isolation.
/// </summary>
[Collection("gpu")]
[Trait("Category", "Gpu")]
public class BloomPyramidTests(GlContextFixture context)
{
    private const int Size = 64;

    [Theory]
    [InlineData(100.0f)]
    [InlineData(5000.0f)]
    [InlineData(Photometry.HalfPrecisionSceneCeiling)]
    public void BloomPyramid_ForASourceFarAboveTheCeiling_ShouldClampToTheCeiling(float sourceLuminance)
    {
        const float ceiling = 4.0f;

        var brightest = RenderPyramid(sourceLuminance, ceiling);

        brightest.Should().BeLessThanOrEqualTo(ceiling);
    }

    [Fact]
    public void BloomPyramid_ForASourceBelowTheCeiling_ShouldPreserveIt()
    {
        const float source = 2.0f;

        var brightest = RenderPyramid(source, maxLuminance: 4.0f);

        brightest.Should().BeGreaterThan(0.0f);
    }

    [Fact]
    public void Render_WhenTheSourceIsTooSmallForAnyMip_ShouldReturnNoTexture()
    {
        const int tooSmall = 4;
        var gl = context.Gl;
        var sourceLuminance = new Faker().Random.Float(1.0f, Photometry.HalfPrecisionSceneCeiling);
        using var bloom = new BloomRenderer(gl);
        var source = UniformEnvironment.CreateTexture2D(gl, sourceLuminance, tooSmall);

        try
        {
            var result = bloom.Render(source, tooSmall, tooSmall, threshold: 1.0f, maxLuminance: 4.0f);

            result.Should().Be(0u);
        }
        finally
        {
            gl.DeleteTexture(source);
        }
    }

    private float RenderPyramid(float sourceLuminance, float maxLuminance)
    {
        var gl = context.Gl;
        using var bloom = new BloomRenderer(gl);

        var source = UniformEnvironment.CreateTexture2D(gl, sourceLuminance, Size);

        try
        {
            var result = bloom.Render(source, Size, Size, threshold: 1.0f, maxLuminance: maxLuminance);

            gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            gl.ActiveTexture(TextureUnit.Texture0);
            gl.BindTexture(TextureTarget.Texture2D, result);

            var pixels = new float[Size * Size * 4];
            unsafe
            {
                fixed (float* destination = pixels)
                {
                    gl.GetTexImage(TextureTarget.Texture2D, 0, PixelFormat.Rgba, PixelType.Float, destination);
                }
            }

            var brightest = 0.0f;
            for (var i = 0; i < pixels.Length; i += 4)
            {
                brightest = MathF.Max(brightest, pixels[i]);
            }

            return brightest;
        }
        finally
        {
            gl.DeleteTexture(source);
        }
    }
}

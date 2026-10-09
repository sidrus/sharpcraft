using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering;
using SharpCraft.Engine.Rendering.PostProcessing;
using Silk.NET.OpenGL;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

/// <summary>
/// Drives the shipped temporal resolve over a static frame, so the assertion is on what the history
/// converges to rather than on the shader read in isolation.
/// </summary>
[Collection("gpu")]
[Trait("Category", "Gpu")]
public class TemporalAaTests(GlContextFixture context)
{
    private const int Size = 16;

    [Theory]
    [InlineData(1.0f)]
    [InlineData(1000.0f)]
    [InlineData(32000.0f)]
    public void Resolve_ForAStaticFrame_ShouldConvergeToThatFrame(float luminance)
    {
        var resolved = Converge(luminance);

        resolved.Should().BeApproximately(luminance, luminance * 0.05f);
    }

    private float Converge(float luminance)
    {
        var gl = context.Gl;
        using var taa = new TemporalAa(gl);
        using var scene = new Framebuffer(gl, Size, Size, hdr: true);

        var current = UniformEnvironment.CreateTexture2D(gl, luminance, Size);
        var viewProjection = Matrix4x4.Identity;

        try
        {
            uint resolved = 0;
            for (var frame = 0; frame < 64; frame++)
            {
                resolved = taa.Resolve(current, scene.DepthTextureHandle, viewProjection, Size, Size);
            }

            gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            gl.ActiveTexture(TextureUnit.Texture0);
            gl.BindTexture(TextureTarget.Texture2D, resolved);

            var pixels = new float[Size * Size * 4];
            unsafe
            {
                fixed (float* destination = pixels)
                {
                    gl.GetTexImage(TextureTarget.Texture2D, 0, PixelFormat.Rgba, PixelType.Float, destination);
                }
            }

            var index = (((Size / 2) * Size) + (Size / 2)) * 4;

            return pixels[index];
        }
        finally
        {
            gl.DeleteTexture(current);
        }
    }
}

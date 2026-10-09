using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using Silk.NET.OpenGL;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

[Collection("gpu")]
[Trait("Category", "Gpu")]
public class OutputTransformTests(GlContextFixture context)
{
    [Theory]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NaN)]
    public void OutputTransform_ForANonFiniteSceneValue_ShouldRenderWhite(float sceneLuminance)
    {
        var display = Resolve(sceneLuminance, gain: 1.0f);

        display.X.Should().BeGreaterThan(0.99f);
    }

    [Theory]
    [InlineData(100.0f)]
    [InlineData(33000.0f)]
    [InlineData(Photometry.HalfPrecisionMaxValue)]
    public void OutputTransform_ForASceneValueFarAboveTheExposureTarget_ShouldRenderWhite(float sceneLuminance)
    {
        var display = Resolve(sceneLuminance, gain: 1.0f);

        display.X.Should().BeGreaterThan(0.99f);
    }

    [Theory]
    [InlineData(float.NegativeInfinity)]
    [InlineData(-1000.0f)]
    [InlineData(-0.5f)]
    public void OutputTransform_ForANegativeSceneValue_ShouldRenderBlack(float sceneLuminance)
    {
        var display = Resolve(sceneLuminance, gain: 1.0f);

        display.X.Should().BeLessThan(0.01f);
    }

    [Fact]
    public void OutputTransform_ForAMeteredMiddleGray_ShouldRenderMiddleGray()
    {
        var display = Resolve(Photometry.MiddleGrayReflectance, gain: PhysicalCamera.ExposureFromAverageLuminance(
            Photometry.LambertianLuminance(1.0f, 1.0f, Photometry.MiddleGrayReflectance)));

        display.X.Should().BeInRange(0.0f, 1.0f);
    }

    [Fact]
    public void OutputTransform_ForABrightBloomSource_ShouldRespondToBloomStrength()
    {
        var gray = Photometry.MiddleGrayReflectance;

        var weak = Resolve(gray, gain: 1.0f, bloomLuminance: BrightBloomSource, bloomStrength: 0.02f);
        var strong = Resolve(gray, gain: 1.0f, bloomLuminance: BrightBloomSource, bloomStrength: 0.5f);

        strong.X.Should().BeGreaterThan(weak.X + 0.05f);
    }

    private const float BrightBloomSource = 4.0f;

    private Vector4 Resolve(float sceneLuminance, float gain, float bloomLuminance = 0.0f, float bloomStrength = 0.0f)
    {
        var gl = context.Gl;
        using var probe = new ShaderProbe(gl, Path.Combine("Passes", "fxaa.frag"));

        var bloom = UniformEnvironment.CreateTexture2D(gl, bloomLuminance, 4);
        var scene = UniformEnvironment.CreateTexture2D(gl, sceneLuminance, 4);
        var exposure = gl.GenBuffer();
        gl.BindBuffer(BufferTargetARB.ShaderStorageBuffer, exposure);
        unsafe
        {
            gl.BufferData(BufferTargetARB.ShaderStorageBuffer, sizeof(float), in gain, BufferUsageARB.StaticDraw);
        }

        gl.BindBufferBase(BufferTargetARB.ShaderStorageBuffer, 5, exposure);

        try
        {
            return probe.Render(program =>
            {
                gl.ActiveTexture(TextureUnit.Texture0);
                gl.BindTexture(TextureTarget.Texture2D, scene);
                program.SetUniform("screenTexture", 0);
                program.SetUniform("inverseScreenSize", new Vector2(0.25f, 0.25f));
                program.SetUniform("time", 0.0f);
                program.SetUniform("isUnderwater", 0);
                program.SetUniform("manualExposure", 1.0f);
                gl.ActiveTexture(TextureUnit.Texture1);
                gl.BindTexture(TextureTarget.Texture2D, bloom);
                program.SetUniform("bloomTexture", 1);
                program.SetUniform("useFXAA", 0);
                program.SetUniform("useBloom", bloomStrength > 0.0f ? 1 : 0);
                program.SetUniform("bloomStrength", bloomStrength);
                program.SetUniform("useLocalExposure", 0);
                program.SetUniform("toneMapMode", 0);
                program.SetUniform("vignetteIntensity", 0.0f);
                program.SetUniform("chromaticAberration", 0.0f);
            });
        }
        finally
        {
            gl.DeleteBuffer(exposure);
            gl.DeleteTexture(scene);
            gl.DeleteTexture(bloom);
        }
    }
}

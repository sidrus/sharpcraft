using System.Numerics;
using AwesomeAssertions;
using Silk.NET.OpenGL;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

[Collection("gpu")]
[Trait("Category", "Gpu")]
public class FurnaceTests(GlContextFixture context)
{
    private const float FurnaceRadiance = 4.0f;
    private const float Tolerance = 0.01f;

    [Theory]
    [InlineData(0.0f)]
    [InlineData(0.15f)]
    [InlineData(0.35f)]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    [InlineData(1.0f)]
    public void EvaluateIBL_WhenDielectricSitsInAWhiteFurnace_ShouldReturnTheEnvironmentRadiance(float roughness)
    {
        var lit = Shade(albedo: 1.0f, metallic: 0.0f, roughness, FurnaceRadiance);

        lit.Should().BeApproximately(FurnaceRadiance, FurnaceRadiance * Tolerance);
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(0.15f)]
    [InlineData(0.35f)]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    [InlineData(1.0f)]
    public void EvaluateIBL_WhenMetalSitsInAWhiteFurnace_ShouldReturnTheEnvironmentRadiance(float roughness)
    {
        var lit = Shade(albedo: 1.0f, metallic: 1.0f, roughness, FurnaceRadiance);

        lit.Should().BeApproximately(FurnaceRadiance, FurnaceRadiance * Tolerance);
    }

    [Theory]
    [InlineData(0.001f)]
    [InlineData(1000.0f)]
    public void EvaluateIBL_WhenFurnaceRadianceChanges_ShouldScaleLinearlyWithIt(float radiance)
    {
        var lit = Shade(albedo: 1.0f, metallic: 0.0f, roughness: 0.5f, radiance);

        lit.Should().BeApproximately(radiance, radiance * Tolerance);
    }

    [Theory]
    [InlineData(0.18f)]
    [InlineData(0.5f)]
    [InlineData(0.81f)]
    public void EvaluateIBL_WhenDielectricAbsorbsPartOfTheFurnace_ShouldNeverReturnMoreThanItReceived(float albedo)
    {
        var lit = Shade(albedo, metallic: 0.0f, roughness: 0.5f, FurnaceRadiance);

        lit.Should().BeLessThan(FurnaceRadiance * (1.0f + Tolerance));
    }

    private float Shade(float albedo, float metallic, float roughness, float radiance)
    {
        var gl = context.Gl;

        using var lutProbe = new ShaderProbe(gl, Path.Combine("Passes", "ibl_brdf_lut.frag"), size: 256);
        lutProbe.Render(_ => { });
        gl.BindTexture(TextureTarget.Texture2D, lutProbe.TextureHandle);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        var irradiance = UniformEnvironment.CreateCubemap(gl, radiance, size: 32, mipLevels: 1);
        var prefilter = UniformEnvironment.CreateCubemap(gl, radiance, size: 32, mipLevels: 5);

        using var probe = new ShaderProbe(gl, Path.Combine("Tests", "furnace.frag"));

        var result = probe.Render(program =>
        {
            gl.ActiveTexture(TextureUnit.Texture0);
            gl.BindTexture(TextureTarget.TextureCubeMap, irradiance);
            gl.ActiveTexture(TextureUnit.Texture1);
            gl.BindTexture(TextureTarget.TextureCubeMap, prefilter);
            gl.ActiveTexture(TextureUnit.Texture2);
            gl.BindTexture(TextureTarget.Texture2D, lutProbe.TextureHandle);

            program.SetUniform("irradianceMap", 0);
            program.SetUniform("prefilterMap", 1);
            program.SetUniform("brdfLUT", 2);
            program.SetUniform("albedo", new Vector3(albedo));
            program.SetUniform("metallic", metallic);
            program.SetUniform("roughness", roughness);
        });

        gl.DeleteTexture(irradiance);
        gl.DeleteTexture(prefilter);

        return result.X;
    }
}

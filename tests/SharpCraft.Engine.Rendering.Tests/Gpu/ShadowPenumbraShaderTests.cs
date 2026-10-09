using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Shadows;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

[Collection("gpu")]
[Trait("Category", "Gpu")]
public class ShadowPenumbraShaderTests(GlContextFixture context)
{
    private const float CascadeRadius = 50.0f;
    private const float DepthRange = 200.0f;
    private const float ShadowMapSize = 2048.0f;

    [Theory]
    [InlineData(0.25f)]
    [InlineData(1.0f)]
    [InlineData(8.0f)]
    [InlineData(30.0f)]
    public void PenumbraRadiusTexels_ForABlockerAtAKnownDistance_ShouldMatchTheSunsPenumbraWidth(float blockerDistance)
    {
        var texelSize = 1.0f / ShadowMapSize;
        var expected = 0.5f * Photometry.SunPenumbraWidth(blockerDistance) / (2.0f * CascadeRadius) / texelSize;

        var radius = Render(blockerDistance / DepthRange, texelSize);

        radius.Should().BeApproximately(expected, expected * 0.01f);
    }

    [Fact]
    public void PenumbraRadiusTexels_WhenTheBlockerTouchesTheReceiver_ShouldVanish()
    {
        var radius = Render(depthDelta: 0.0f, texelSize: 1.0f / ShadowMapSize);

        radius.Should().Be(0.0f);
    }

    private float Render(float depthDelta, float texelSize)
    {
        using var probe = new ShaderProbe(context.Gl, "Tests/penumbra.frag");

        return probe.Render(program =>
        {
            program.SetUniform("depthDelta", depthDelta);
            program.SetUniform("depthRange", DepthRange);
            program.SetUniform("penumbraScale", ShadowCascades.PenumbraScale(CascadeRadius));
            program.SetUniform("texelSize", texelSize);
        }).X;
    }
}

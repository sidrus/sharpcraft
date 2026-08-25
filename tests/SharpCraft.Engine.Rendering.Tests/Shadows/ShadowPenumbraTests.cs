using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Shadows;

namespace SharpCraft.Engine.Rendering.Tests.Shadows;

public class ShadowPenumbraTests
{
    [Fact]
    public void PenumbraScale_WhenCascadeCoversOneHundredMeters_ShouldMatchTheSolarPenumbraInTexels()
    {
        var scale = ShadowCascades.PenumbraScale(cascadeRadius: 50.0f);

        scale.Should().BeApproximately(Photometry.SunPenumbraWidth(1.0f) / 100.0f, 1e-9f);
    }

    [Fact]
    public void PenumbraScale_WhenAppliedToAOneMeterPost_ShouldWidenTheShadowByNineMillimeters()
    {
        const float cascadeRadius = 32.0f;

        var penumbraInWorldUnits = ShadowCascades.PenumbraScale(cascadeRadius) * 1.0f * (cascadeRadius * 2.0f);

        penumbraInWorldUnits.Should().BeApproximately(0.0093085f, 1e-6f);
    }

    [Fact]
    public void PenumbraScale_WhenCascadeGrows_ShouldShrinkInProportion()
    {
        var near = ShadowCascades.PenumbraScale(cascadeRadius: 25.0f);

        var far = ShadowCascades.PenumbraScale(cascadeRadius: 100.0f);

        far.Should().BeApproximately(near / 4.0f, near * 1e-5f);
    }

    [Fact]
    public void Compute_WhenCascadesAreBuilt_ShouldReportAPenumbraScalePerCascade()
    {
        var result = ComputeCascades(cascadeCount: 4);

        result.PenumbraScales.Should().HaveCount(4);
    }

    [Fact]
    public void Compute_WhenCascadesGetLarger_ShouldReportShrinkingPenumbraScales()
    {
        var result = ComputeCascades(cascadeCount: 4);

        result.PenumbraScales.Should().BeInDescendingOrder();
    }

    [Fact]
    public void Compute_WhenCascadesAreBuilt_ShouldReportEveryPenumbraScaleAsPositive()
    {
        var result = ComputeCascades(cascadeCount: 4);

        result.PenumbraScales.Should().AllSatisfy(scale => scale.Should().BePositive());
    }

    [Fact]
    public void Compute_WhenCascadesAreBuilt_ShouldReportADepthRangePerCascade()
    {
        var result = ComputeCascades(cascadeCount: 4);

        result.DepthRanges.Should().HaveCount(4).And.BeInAscendingOrder();
    }

    private static ShadowCascades.Result ComputeCascades(int cascadeCount) =>
        ShadowCascades.Compute(
            view: Matrix4x4.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            projection: ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), 16.0f / 9.0f, 0.1f),
            lightDir: Vector3.Normalize(new Vector3(0.3f, -1.0f, 0.2f)),
            shadowDistance: 256.0f,
            shadowMapSize: 2048,
            cascadeCount: cascadeCount);
}

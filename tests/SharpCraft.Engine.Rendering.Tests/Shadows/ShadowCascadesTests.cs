using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Shadows;

namespace SharpCraft.Engine.Rendering.Tests.Shadows;

public class ShadowCascadesTests
{
    private const int CascadeCount = 4;
    private const uint ShadowMapSize = 2048;
    private const float DepthTolerance = 1e-5f;

    private static readonly (float X, float Y)[] _cornerSigns = [(-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f)];

    private readonly Faker _faker = new();
    private readonly Vector3 _position;
    private readonly Vector3 _forward;
    private readonly float _fovY;
    private readonly float _aspect;
    private readonly float _near;
    private readonly Matrix4x4 _view;
    private readonly Matrix4x4 _projection;
    private readonly Vector3 _lightDir;
    private readonly float _shadowDistance;

    public ShadowCascadesTests()
    {
        _position = new Vector3(_faker.Random.Float(-32f, 32f), _faker.Random.Float(0f, 64f), _faker.Random.Float(-32f, 32f));
        var yaw = _faker.Random.Float(0f, MathF.Tau);
        var pitch = float.DegreesToRadians(_faker.Random.Float(-60f, 60f));
        _forward = new Vector3(MathF.Cos(pitch) * MathF.Cos(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Sin(yaw));
        _fovY = float.DegreesToRadians(_faker.Random.Float(50f, 90f));
        _aspect = _faker.Random.Float(1f, 2.4f);
        _near = _faker.Random.Float(0.05f, 0.5f);
        _view = Matrix4x4.CreateLookAt(_position, _position + _forward, Vector3.UnitY);
        _projection = ReversedZ.InfinitePerspective(_fovY, _aspect, _near);
        var sunAzimuth = _faker.Random.Float(0f, MathF.Tau);
        var sunElevation = float.DegreesToRadians(_faker.Random.Float(10f, 80f));
        _lightDir = -new Vector3(MathF.Cos(sunElevation) * MathF.Cos(sunAzimuth), MathF.Sin(sunElevation), MathF.Cos(sunElevation) * MathF.Sin(sunAzimuth));
        _shadowDistance = _faker.Random.Float(100f, 400f);
    }

    [Fact]
    public void ComputeReversedDepth_AtTheCascadeCenter_ShouldMapToHalfDepth()
    {
        var result = ComputeReversed();

        var depths = Enumerable.Range(0, CascadeCount).Select(c => ProjectDepth(LocateCascadeCenter(result, c), result.LightSpaceMatrices[c]));

        depths.Should().AllSatisfy(depth => depth.Should().BeApproximately(0.5f, DepthTolerance));
    }

    [Fact]
    public void ComputeReversedDepth_WhenThePointMovesTowardTheSun_ShouldMapToAGreaterDepth()
    {
        var result = ComputeReversed();
        var cascade = _faker.Random.Int(0, CascadeCount - 1);
        var center = LocateCascadeCenter(result, cascade);
        var step = _faker.Random.Float(0.1f, 1.9f) * MeasureSliceRadius(result, cascade);

        var centerDepth = ProjectDepth(center, result.LightSpaceMatrices[cascade]);
        var towardSunDepth = ProjectDepth(center - _lightDir * step, result.LightSpaceMatrices[cascade]);

        towardSunDepth.Should().BeGreaterThan(centerDepth);
    }

    [Fact]
    public void ComputeReversedDepth_OnTheLightsNearPlane_ShouldMapToOne()
    {
        var result = ComputeReversed();

        var depths = Enumerable.Range(0, CascadeCount)
            .Select(c => ProjectDepth(LocateCascadeCenter(result, c) - _lightDir * 2f * MeasureSliceRadius(result, c), result.LightSpaceMatrices[c]));

        depths.Should().AllSatisfy(depth => depth.Should().BeApproximately(1f, DepthTolerance));
    }

    [Fact]
    public void ComputeReversedDepth_AtTheFarEndOfTheRange_ShouldMapToZero()
    {
        var result = ComputeReversed();

        var depths = Enumerable.Range(0, CascadeCount)
            .Select(c => ProjectDepth(LocateCascadeCenter(result, c) + _lightDir * 2f * MeasureSliceRadius(result, c), result.LightSpaceMatrices[c]));

        depths.Should().AllSatisfy(depth => depth.Should().BeApproximately(0f, DepthTolerance));
    }

    [Fact]
    public void ComputeReversedDepth_ForAnyWorldPoint_ShouldKeepComputesXAndY()
    {
        var conventional = ShadowCascades.Compute(
            _view,
            _projection,
            _lightDir,
            ShadowMapSettings.ShadowDistance,
            ShadowMapSettings.MapSize,
            ShadowMapSettings.CascadeCount);
        var reversed = ComputeReversed();
        var point = new Vector3(_faker.Random.Float(-100f, 100f), _faker.Random.Float(-100f, 100f), _faker.Random.Float(-100f, 100f));

        var reversedXy = reversed.LightSpaceMatrices.Select(matrix => ProjectXy(point, matrix));
        var conventionalXy = conventional.LightSpaceMatrices.Select(matrix => ProjectXy(point, matrix));

        reversedXy.Should().Equal(conventionalXy, (actual, expected) => Vector2.Distance(actual, expected) < 1e-5f);
    }

    [Fact]
    public void Compute_WhenCascadesAreBuilt_ShouldAscendSplitDepthsToTheShadowDistance()
    {
        var result = ComputeConventional();

        result.SplitDepths.Should().BeInAscendingOrder();
        result.SplitDepths[^1].Should().BeApproximately(_shadowDistance, _shadowDistance * 1e-5f);
    }

    [Fact]
    public void Compute_ForAnyNearAndFar_ShouldBlendLogarithmicAndUniformSplits()
    {
        var lambda = _faker.Random.Float(0f, 1f);

        var result = ShadowCascades.Compute(_view, _projection, _lightDir, _shadowDistance, ShadowMapSize, CascadeCount, lambda);

        var expected = Enumerable.Range(1, CascadeCount)
            .Select(i => (float)i / CascadeCount)
            .Select(p => lambda * _near * MathF.Pow(_shadowDistance / _near, p) + (1f - lambda) * (_near + (_shadowDistance - _near) * p));
        result.SplitDepths.Should().Equal(expected, (actual, split) => MathF.Abs(actual - split) <= split * 1e-5f);
    }

    [Fact]
    public void Compute_ForEachSlice_ShouldProjectEveryCornerInsideTheCascade()
    {
        var result = ComputeConventional();

        var projected = Enumerable.Range(0, CascadeCount)
            .SelectMany(c => ListSliceCorners(result, c).Select(corner => ProjectXy(corner, result.LightSpaceMatrices[c])))
            .SelectMany(xy => new[] { xy.X, xy.Y });

        projected.Should().AllSatisfy(coordinate => coordinate.Should().BeInRange(-1f, 1f));
    }

    [Fact]
    public void Compute_ForEachCascade_ShouldPlaceTheWorldOriginOnTheTexelGrid()
    {
        var result = ComputeConventional();

        var texelOffsets = result.LightSpaceMatrices
            .Select(matrix => ProjectXy(Vector3.Zero, matrix) * (ShadowMapSize / 2f))
            .SelectMany(texels => new[] { texels.X - MathF.Round(texels.X), texels.Y - MathF.Round(texels.Y) });

        texelOffsets.Should().AllSatisfy(offset => offset.Should().BeApproximately(0f, 1e-3f));
    }

    private ShadowCascades.Result ComputeConventional() =>
        ShadowCascades.Compute(_view, _projection, _lightDir, _shadowDistance, ShadowMapSize, CascadeCount);

    private ShadowCascades.Result ComputeReversed() =>
        ShadowCascades.ComputeReversedDepth(new CameraData(_view, _projection, _position, _faker.Random.Int(64, 1920), _faker.Random.Int(64, 1080)), _lightDir);

    private float FindSliceNear(ShadowCascades.Result result, int cascade) => cascade == 0 ? _near : result.SplitDepths[cascade - 1];

    private Vector3 LocateCascadeCenter(ShadowCascades.Result result, int cascade) =>
        _position + _forward * ((FindSliceNear(result, cascade) + result.SplitDepths[cascade]) / 2f);

    private IEnumerable<Vector3> ListSliceCorners(ShadowCascades.Result result, int cascade)
    {
        var right = Vector3.Normalize(Vector3.Cross(_forward, Vector3.UnitY));
        var up = Vector3.Cross(right, _forward);
        var tanHalfV = MathF.Tan(_fovY / 2f);
        foreach (var distance in new[] { FindSliceNear(result, cascade), result.SplitDepths[cascade] })
        {
            var halfHeight = distance * tanHalfV;
            var halfWidth = halfHeight * _aspect;
            foreach (var (sx, sy) in _cornerSigns)
            {
                yield return _position + _forward * distance + right * (sx * halfWidth) + up * (sy * halfHeight);
            }
        }
    }

    private static float MeasureSliceRadius(ShadowCascades.Result result, int cascade) => result.DepthRanges[cascade] / 4f;

    private static float ProjectDepth(Vector3 point, Matrix4x4 matrix)
    {
        var clip = Vector4.Transform(new Vector4(point, 1f), matrix);
        return clip.Z / clip.W;
    }

    private static Vector2 ProjectXy(Vector3 point, Matrix4x4 matrix)
    {
        var clip = Vector4.Transform(new Vector4(point, 1f), matrix);
        return new Vector2(clip.X, clip.Y) / clip.W;
    }
}

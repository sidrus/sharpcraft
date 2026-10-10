using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class FrameConstantsUploadTests
{
    private const uint IblFlag = 1;

    private readonly Faker _faker = new();

    [Fact]
    public void Create_WhenTheFrameHasNoShadows_ShouldLeaveReceiversFullyLit()
    {
        var constants = FrameConstantsUpload.Create(CreateContext(_faker.Random.Bool()), new FrameLighting(null, null, null));

        constants.CascadeCount.Should().Be(0);
        constants.ShadowMapIndex.Should().Be(0);
    }

    [Fact]
    public void Create_WhenTheFrameHasShadows_ShouldCountTheirCascades()
    {
        var shadows = CreateShadows();

        var constants = FrameConstantsUpload.Create(CreateContext(_faker.Random.Bool()), new FrameLighting(shadows, null, null));

        constants.CascadeCount.Should().Be((uint)shadows.Cascades.LightSpaceMatrices.Length);
        constants.ShadowMapIndex.Should().Be(shadows.Map.Value);
    }

    [Fact]
    public void Create_WhenIblMapsAreSetAndEnabled_ShouldSetTheIblFlag()
    {
        var constants = FrameConstantsUpload.Create(CreateContext(true), new FrameLighting(null, CreateIblMaps(), null));

        constants.LightingFlags.Should().Be(IblFlag);
    }

    [Fact]
    public void Create_WhenIblIsDisabled_ShouldClearTheIblFlag()
    {
        var constants = FrameConstantsUpload.Create(CreateContext(false), new FrameLighting(null, CreateIblMaps(), null));

        constants.LightingFlags.Should().Be(0);
    }

    [Fact]
    public void Create_WhenTheFrameHasNoIblMaps_ShouldClearTheIblFlag()
    {
        var constants = FrameConstantsUpload.Create(CreateContext(true), new FrameLighting(null, null, null));

        constants.LightingFlags.Should().Be(0);
    }

    [Fact]
    public void Create_WhenIblMapsAreSetAndEnabled_ShouldUseTheLastPrefilterMipAsTheMaxMip()
    {
        var ibl = CreateIblMaps();

        var constants = FrameConstantsUpload.Create(CreateContext(true), new FrameLighting(null, ibl, null));

        constants.PrefilterMaxMip.Should().Be(ibl.PrefilterMipCount - 1);
    }

    private RenderContext CreateContext(bool useIbl)
    {
        var position = new Vector3(_faker.Random.Float(-100.0f, 100.0f), _faker.Random.Float(0.0f, 100.0f), _faker.Random.Float(-100.0f, 100.0f));
        var width = _faker.Random.Int(64, 1920);
        var height = _faker.Random.Int(64, 1080);
        var context = RenderContextBuilder.Build(
            view: Matrix4x4.CreateLookAt(position, position + Vector3.UnitZ, Vector3.UnitY),
            projection: ReversedZ.InfinitePerspective(float.DegreesToRadians(_faker.Random.Float(40.0f, 100.0f)), (float)width / height, 0.1f),
            cameraPosition: position,
            fogColor: Vector3.One,
            viewDistance: _faker.Random.Float(16.0f, 512.0f),
            screenWidth: width,
            screenHeight: height,
            sun: new DirectionalLightData(-Vector3.UnitY, Vector3.One, _faker.Random.Float(1.0f, 100000.0f)),
            pointLights: [],
            isUnderwater: false,
            time: _faker.Random.Float(0.0f, 1000.0f),
            settings: new GraphicsSettings(),
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f);
        return context with { Effects = context.Effects with { UseIbl = useIbl } };
    }

    private ShadowLighting CreateShadows()
    {
        var count = _faker.Random.Int(1, ShadowMapSettings.CascadeCount);
        var cascades = new ShadowCascades.Result(
            [.. Enumerable.Range(0, count).Select(_ => Matrix4x4.CreateScale(_faker.Random.Float(0.1f, 2.0f)))],
            [.. Enumerable.Range(0, count).Select(_ => _faker.Random.Float(1.0f, 300.0f))],
            [.. Enumerable.Range(0, count).Select(_ => _faker.Random.Float(1e-5f, 1e-2f))],
            [.. Enumerable.Range(0, count).Select(_ => _faker.Random.Float(10.0f, 1000.0f))]);
        return new ShadowLighting(cascades, CreateIndex());
    }

    private IblMaps CreateIblMaps() => new(CreateIndex(), CreateIndex(), CreateIndex(), _faker.Random.Int(1, 12));

    private BindlessIndex CreateIndex() => new(_faker.Random.UInt(1, 262143));
}

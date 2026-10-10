using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ContactShadowTests(GpuDeviceFixture fixture)
{
    private const float FarGroundDistance = 2.0f;

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForGroundBesideTheCubeBaseOnItsShadowSide_ShouldStoreFullShadow(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = CreateScene(device);
        var texel = scene.FindTexel(new Vector3(ContactShadowScene.CubeHalfSize + CreateBaseGap(), 0.0f, CreateBaseZ()));

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        Read(frame.Shadows, texel).Should().Be(0.0f);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForGroundTwoMetersFromTheCube_ShouldStoreNoShadow(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = CreateScene(device);
        var texel = scene.FindTexel(new Vector3(_faker.Random.Float(-0.4f, 0.4f), 0.0f, -ContactShadowScene.CubeHalfSize - FarGroundDistance));

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        Read(frame.Shadows, texel).Should().Be(1.0f);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForGroundBesideTheCubeBaseOnItsSunSide_ShouldStoreNoShadow(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = CreateScene(device);
        var texel = scene.FindTexel(new Vector3(-ContactShadowScene.CubeHalfSize - CreateBaseGap(), 0.0f, CreateBaseZ()));

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        Read(frame.Shadows, texel).Should().Be(1.0f);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhereTheDepthIsCleared_ShouldStoreNoShadow(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = CreateScene(device);

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        var sky = frame.Depth
            .Select((texel, index) => (texel.X, index))
            .Where(texel => texel.X == 0.0f)
            .Select(texel => frame.Shadows[texel.index].X)
            .ToList();
        sky.Should().NotBeEmpty();
        sky.Should().AllSatisfy(shadow => shadow.Should().Be(1.0f));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float Read(Vector4[] texels, (int X, int Y) texel) => texels[(texel.Y * ContactShadowScene.Width) + texel.X].X;

    private ContactShadowScene CreateScene(IGpuDevice device) => new(device, _faker.Random.Float(20.0f, 40.0f));

    private float CreateBaseGap() => _faker.Random.Float(0.01f, 0.05f);

    private float CreateBaseZ() => _faker.Random.Float(0.05f, 0.08f);
}

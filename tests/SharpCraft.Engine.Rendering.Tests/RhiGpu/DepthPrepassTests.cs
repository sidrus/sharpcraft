using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class DepthPrepassTests(GpuDeviceFixture fixture)
{
    private const float NormalTolerance = 1e-3f;
    private const float RoughnessTolerance = 1e-3f;
    private const float DefaultRoughness = 0.7f;
    private const float StillVelocityTolerance = 1e-6f;
    private const float VelocityTolerance = 2e-3f;
    private const float DepthTolerance = 1e-4f;
    private const float BlockFrontFace = 0.5f;

    private static readonly Vector4 _clearedNormalRoughness = new(0.0f, 0.0f, 0.0f, 1.0f);
    private static readonly Plane _groundPlane = new(Vector3.UnitY, 0.0f);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForAGroundPoint_ShouldStoreTheUpNormal(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);
        var texel = scene.FindTexel(CreateGroundPoint());

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        Vector4[] normal = [ReadNormal(frame, texel)];
        normal.ShouldBeApproximately([new Vector4(Vector3.UnitY, 0.0f)], NormalTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForAPointOnTheBlockFrontFace_ShouldStoreTheFrontNormal(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);
        var texel = scene.FindTexel(new Vector3(_faker.Random.Float(-0.4f, 0.4f), _faker.Random.Float(0.1f, 0.9f), BlockFrontFace));

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        Vector4[] normal = [ReadNormal(frame, texel)];
        normal.ShouldBeApproximately([new Vector4(Vector3.UnitZ, 0.0f)], NormalTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhenTheSpecularMapIsOff_ShouldStoreTheDefaultRoughnessForEveryGeometryTexel(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device) { UseSpecularMap = false };

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        var roughness = SelectGeometryTexels(frame)
            .Select(index => frame.NormalRoughness[index].W)
            .ToList();
        roughness.Should().NotBeEmpty();
        roughness.Should().AllSatisfy(value => value.Should().BeApproximately(DefaultRoughness, RoughnessTolerance));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForTheSky_ShouldStoreTheClearedNormalRoughnessAndNoVelocity(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        var sky = frame.Depth
            .Select((texel, index) => (texel.X, index))
            .Where(texel => texel.X == 0.0f)
            .Select(texel => texel.index)
            .ToList();
        sky.Should().NotBeEmpty();
        sky.Select(index => frame.NormalRoughness[index]).Should().AllSatisfy(texel => texel.Should().Be(_clearedNormalRoughness));
        sky.Select(index => ReadVelocity(frame, index)).Should().AllSatisfy(velocity => velocity.Should().Be(Vector2.Zero));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhenThePreviousViewProjectionIsTheCurrentOne_ShouldStoreNoVelocity(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);
        scene.PreviousViewProjection = scene.Context.Camera.ViewProjection;
        scene.AddStaticQuad(CreateFloatingPoint());

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        Enumerable
            .Range(0, frame.Velocity.Length)
            .Select(index => ReadVelocity(frame, index).Length())
            .Should()
            .AllSatisfy(speed => speed.Should().BeLessThanOrEqualTo(StillVelocityTolerance));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhenThePreviousCameraIsTranslated_ShouldStoreTheScreenUvDifferenceOfTheGroundPoint(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);
        var camera = scene.Context.Camera;
        var offset = new Vector3(_faker.Random.Float(-0.5f, 0.5f), _faker.Random.Float(-0.5f, 0.5f), _faker.Random.Float(-0.5f, 0.5f));
        var previous = Matrix4x4.CreateTranslation(-offset) * camera.ViewProjection;
        scene.PreviousViewProjection = previous;
        var texel = scene.FindTexel(CreateGroundPoint());
        var ground = scene.FindRayHit(texel, _groundPlane);

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        var expected = CalculateScreenUv(ground, camera.ViewProjection) - CalculateScreenUv(ground, previous);
        var velocity = ReadVelocity(frame, Index(texel));
        velocity.X.Should().BeApproximately(expected.X, VelocityTolerance);
        velocity.Y.Should().BeApproximately(expected.Y, VelocityTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForAStaticMeshQuadAboveTheGround_ShouldStoreTheDepthOfItsCenterTexel(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);
        var center = CreateFloatingPoint();
        scene.AddStaticQuad(center);
        var texel = scene.FindTexel(center);

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        var expected = scene.CalculateDepth(scene.FindRayHit(texel, new Plane(Vector3.UnitZ, -center.Z)));
        frame.Depth[Index(texel)].X.Should().BeApproximately(expected, DepthTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static Vector2 CalculateScreenUv(Vector3 world, Matrix4x4 viewProjection)
    {
        var clip = Vector4.Transform(new Vector4(world, 1.0f), viewProjection);
        return new Vector2((clip.X / clip.W * 0.5f) + 0.5f, 0.5f - (clip.Y / clip.W * 0.5f));
    }

    private static IEnumerable<int> SelectGeometryTexels(GtaoFrame frame) =>
        frame.Depth
            .Select((texel, index) => (texel.X, index))
            .Where(texel => texel.X > 0.0f)
            .Select(texel => texel.index);

    private static int Index((int X, int Y) texel) => (texel.Y * GtaoScene.Width) + texel.X;

    private static Vector4 ReadNormal(GtaoFrame frame, (int X, int Y) texel) => frame.NormalRoughness[Index(texel)] with { W = 0.0f };

    private static Vector2 ReadVelocity(GtaoFrame frame, int index) => new(frame.Velocity[index].X, frame.Velocity[index].Y);

    private Vector3 CreateGroundPoint() => new(_faker.Random.Float(-4.0f, 4.0f), 0.0f, _faker.Random.Float(2.0f, 8.0f));

    private Vector3 CreateFloatingPoint() => new(_faker.Random.Float(-3.0f, 3.0f), _faker.Random.Float(1.5f, 3.0f), _faker.Random.Float(2.0f, 5.0f));
}

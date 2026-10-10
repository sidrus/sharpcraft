using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Pipeline;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class FrameCameraTests
{
    private const float NdcTolerance = 1e-5f;

    private readonly Faker _faker = new();

    [Fact]
    public void Create_WhenNoPreviousViewProjectionIsGiven_ShouldUseTheUnjitteredViewProjection()
    {
        var camera = CreateCamera();

        var frameCamera = FrameCamera.Create(camera, _faker.Random.Int(0, int.MaxValue), _faker.Random.Bool(), null);

        frameCamera.PreviousViewProjection.Should().Be(camera.ViewProjection);
    }

    [Fact]
    public void Create_WhenTaaIsOff_ShouldDrawWithTheUnjitteredViewProjection()
    {
        var camera = CreateCamera();

        var frameCamera = FrameCamera.Create(camera, _faker.Random.Int(0, int.MaxValue), false, null);

        frameCamera.ViewProjection.Should().Be(frameCamera.UnjitteredViewProjection);
        frameCamera.Jitter.Should().Be(Vector2.Zero);
    }

    [Fact]
    public void Create_WhenTaaIsOn_ShouldShiftEveryNdcPositionByTheJitter()
    {
        var camera = CreateCamera();
        var depth = _faker.Random.Float(1.0f, 100.0f);
        var viewPoint = new Vector3(_faker.Random.Float(-0.3f, 0.3f) * depth, _faker.Random.Float(-0.3f, 0.3f) * depth, -depth);
        Matrix4x4.Invert(camera.View, out var inverseView);
        var world = Vector3.Transform(viewPoint, inverseView);

        var frameCamera = FrameCamera.Create(camera, _faker.Random.Int(0, int.MaxValue), true, null);

        var shift = ProjectToNdc(world, frameCamera.ViewProjection) - ProjectToNdc(world, frameCamera.UnjitteredViewProjection);
        frameCamera.Jitter.Should().NotBe(Vector2.Zero);
        shift.X.Should().BeApproximately(frameCamera.Jitter.X, NdcTolerance);
        shift.Y.Should().BeApproximately(frameCamera.Jitter.Y, NdcTolerance);
    }

    private static Vector2 ProjectToNdc(Vector3 world, Matrix4x4 viewProjection)
    {
        var clip = Vector4.Transform(new Vector4(world, 1.0f), viewProjection);
        return new Vector2(clip.X, clip.Y) / clip.W;
    }

    private CameraData CreateCamera()
    {
        var position = new Vector3(_faker.Random.Float(-100.0f, 100.0f), _faker.Random.Float(0.0f, 100.0f), _faker.Random.Float(-100.0f, 100.0f));
        var target = position + Vector3.Normalize(new Vector3(_faker.Random.Float(-1.0f, 1.0f), _faker.Random.Float(-0.5f, 0.5f), _faker.Random.Float(0.5f, 1.0f)));
        var width = _faker.Random.Int(64, 1920);
        var height = _faker.Random.Int(64, 1080);
        var fieldOfView = float.DegreesToRadians(_faker.Random.Float(40.0f, 100.0f));
        return new CameraData(
            Matrix4x4.CreateLookAt(position, target, Vector3.UnitY),
            ReversedZ.InfinitePerspective(fieldOfView, (float)width / height, _faker.Random.Float(0.05f, 0.5f)),
            position,
            width,
            height);
    }
}

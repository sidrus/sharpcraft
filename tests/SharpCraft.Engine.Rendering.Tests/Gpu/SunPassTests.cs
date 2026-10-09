using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Renderers;
using SharpCraft.Engine.Rendering.Shaders;
using SharpCraft.Sdk.UI;
using Silk.NET.OpenGL;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

/// <summary>
/// Renders the shipped sun pass into a real half-precision scene target, so the assertion is on the
/// value the pipeline actually writes rather than on the shader in isolation.
/// </summary>
[Collection("gpu")]
[Trait("Category", "Gpu")]
public class SunPassTests(GlContextFixture context)
{
    private const int Size = 64;
    private const float DiskCenterFieldOfViewDegrees = 5.0f;

    [Theory]
    [InlineData(45.0f)]
    [InlineData(90.0f)]
    public void SunPass_WhenTheDiskFitsTheSceneCeiling_ShouldWriteThePreExposedDiskLuminance(float elevationDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var expected = Photometry.SunDiskLuminance(DaylightModel.DirectNormalIlluminance(elevation))
            * DaylightModel.PreExposure(elevation);

        var center = RenderDiskCenter(elevationDegrees);

        center.X.Should().BeApproximately(expected, expected * 0.01f);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(5.0f)]
    [InlineData(15.0f)]
    [InlineData(20.0f)]
    [InlineData(30.0f)]
    [InlineData(45.0f)]
    [InlineData(90.0f)]
    public void SunPass_AtAnySunElevation_ShouldLeaveTheAdditivePassesHeadroom(float elevationDegrees)
    {
        var center = RenderDiskCenter(elevationDegrees);

        center.X.Should().BeLessThanOrEqualTo(Photometry.HalfPrecisionSceneCeiling);
    }

    [Fact]
    public void SunPass_AtZenith_ShouldSubtendTheSolarAngularDiameter()
    {
        const int wide = 512;
        const float fieldOfViewDegrees = 5.0f;
        var halfHeight = MathF.Tan(float.DegreesToRadians(fieldOfViewDegrees) * 0.5f);
        var expected = 2.0f * MathF.Tan(Photometry.SunAngularRadiusRadians) / halfHeight * (wide / 2.0f);

        var lit = MeasureDiskDiameterInPixels(wide, fieldOfViewDegrees);

        lit.Should().BeApproximately(expected, expected * 0.1f);
    }

    private float MeasureDiskDiameterInPixels(int size, float fieldOfViewDegrees)
    {
        var pixels = Render(90.0f, size, fieldOfViewDegrees);
        var row = size / 2;
        var lit = 0;

        for (var x = 0; x < size; x++)
        {
            if (pixels[((row * size) + x) * 4] > 0.0f)
            {
                lit++;
            }
        }

        return lit;
    }

    private Vector3 RenderDiskCenter(float elevationDegrees)
    {
        var pixels = Render(elevationDegrees, Size, DiskCenterFieldOfViewDegrees);
        var index = (((Size / 2) * Size) + (Size / 2)) * 4;

        return new Vector3(pixels[index], pixels[index + 1], pixels[index + 2]);
    }

    private float[] Render(float elevationDegrees, int size, float fieldOfViewDegrees)
    {
        var gl = context.Gl;
        var elevation = float.DegreesToRadians(elevationDegrees);
        var travelDirection = new Vector3(-MathF.Cos(elevation), -MathF.Sin(elevation), 0.0f);
        var toSun = -travelDirection;

        var view = Matrix4x4.CreateLookAt(Vector3.Zero, toSun, Vector3.UnitZ);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(float.DegreesToRadians(fieldOfViewDegrees), 1.0f, 0.1f, 1000.0f);

        var renderContext = RenderContextBuilder.Build(
            view: view,
            projection: projection,
            cameraPosition: Vector3.Zero,
            fogColor: Vector3.One,
            viewDistance: 128.0f,
            screenWidth: size,
            screenHeight: size,
            sun: new DirectionalLightData(
                travelDirection, Vector3.One, DaylightModel.DirectNormalIlluminance(elevation)),
            pointLights: [],
            isUnderwater: false,
            time: 0.0f,
            settings: new GraphicsSettings(),
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f);

        using var framebuffer = new Framebuffer(gl, size, size, hdr: true);
        using var sceneUbo = new UniformBufferObject<SceneData>(gl, 0);
        using var renderer = new SunRenderer(gl);

        sceneUbo.Update(new SceneData
        {
            ViewProjection = view * projection,
            ViewPos = new Vector4(Vector3.Zero, 1.0f),
            View = view
        });

        framebuffer.Bind();
        gl.Viewport(0, 0, (uint)size, (uint)size);
        gl.Disable(EnableCap.DepthTest);
        gl.ClearColor(0.0f, 0.0f, 0.0f, 1.0f);
        gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        renderer.Render(renderContext);

        gl.Finish();
        var pixels = new float[size * size * 4];
        unsafe
        {
            fixed (float* destination = pixels)
            {
                gl.ReadPixels(0, 0, (uint)size, (uint)size, PixelFormat.Rgba, PixelType.Float, destination);
            }
        }

        framebuffer.Unbind();

        return pixels;
    }
}

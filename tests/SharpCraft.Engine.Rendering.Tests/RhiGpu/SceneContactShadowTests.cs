using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SceneContactShadowTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const float GroundTop = 1.0f;
    private const float SunElevationDegrees = 30.0f;
    private const float PanelHalfWidth = 1.5f;
    private const float PanelHeight = 0.6f;
    private const float StripStart = 0.05f;
    private const float StripEnd = 0.25f;
    private const float MaxShadowedFraction = 0.8f;

    private static readonly Vector3 _panelBase = new(8.0f, GroundTop, -7.5f);
    private static readonly Vector3 _lumaWeights = new(0.2126f, 0.7152f, 0.0722f);

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WithContactShadowsAndAPanelStandingInTheSun_ShouldDarkenTheGroundAtItsBase(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        scene.SunElevationDegrees = SunElevationDegrees;
        var towardSun = Vector3.Normalize(scene.ToSun with { Y = 0.0f });
        scene.AddStaticMesh(CreatePanel(towardSun), new RgbaImage(1, 1, [128, 128, 128, 255])).Place(_panelBase);
        scene.Settings.UseContactShadows = false;
        scene.RenderUntilMeshed();
        var without = scene.CaptureFrame();
        scene.Settings.UseContactShadows = true;

        var with = scene.CaptureFrame();

        var strip = SelectGroundTexels(towardSun);
        var fraction = CalculateMeanLuminance(with, strip) / CalculateMeanLuminance(without, strip);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Luminance over {strip.Count} texels at the panel's base is {fraction:F3} of the luminance without contact shadows."));
        fraction.Should().BeLessThan(MaxShadowedFraction);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float[] CreatePanel(Vector3 towardSun)
    {
        var side = Vector3.Cross(Vector3.UnitY, towardSun) * PanelHalfWidth;
        var top = Vector3.UnitY * PanelHeight;
        Vector3[] corners = [-side, side, side + top, -side, side + top, top - side];
        return [.. corners.SelectMany(corner => new[] { corner.X, corner.Y, corner.Z, 0.5f, 0.5f, -towardSun.X, -towardSun.Y, -towardSun.Z })];
    }

    private static List<int> SelectGroundTexels(Vector3 towardSun)
    {
        var side = Vector3.Cross(Vector3.UnitY, towardSun);
        return Enumerable.Range(0, SyntheticScene.Width * SyntheticScene.Height)
            .Where(index =>
            {
                if (SyntheticScene.FindGroundPosition(index, GroundTop) is not { } ground)
                {
                    return false;
                }

                var offset = ground - _panelBase;
                var distance = -Vector3.Dot(offset, towardSun);
                return distance is > StripStart and < StripEnd && MathF.Abs(Vector3.Dot(offset, side)) < PanelHalfWidth - StripEnd;
            })
            .ToList();
    }

    private static float CalculateMeanLuminance(SyntheticFrame frame, List<int> texels) =>
        texels.Average(index => Vector3.Dot(new Vector3(frame.SceneColor[index].X, frame.SceneColor[index].Y, frame.SceneColor[index].Z), _lumaWeights)) / frame.PreExposure;
}

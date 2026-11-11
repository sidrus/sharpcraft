using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using SharpCraft.Sdk.Resources;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SceneMaterialTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const int MaterialSize = 16;
    private const int CheckerCell = 4;
    private const int BlockY = 1;
    private const int BlockZ = -6;
    private const int WallFirstX = 6;
    private const int WallLastX = 10;
    private const float NightElevationDegrees = -60.0f;
    private const float BlockEmissionLuminance = 1000.0f;
    private const float EmissionTolerance = 0.05f;
    private const float FaceRadiusPixels = 1.5f;
    private const float MinRelativeParallaxChange = 0.1f;
    private const float SceneColorTolerance = 1e-3f;
    private const byte FullEmission = 254;
    private const byte NoEmission = 255;
    private const byte DeepestHeight = 1;
    private const byte SurfaceHeight = 255;
    private const int EdgeBandTexels = 6;
    private const int LongWallLastX = 15;
    private const float SeamTolerance = 0.1f;
    private const float FaceBottomV = 0.9f;
    private const float DaylightMinEv100 = 13.0f;
    private const float DaylightMaxEv100 = 15.0f;

    private static readonly ResourceLocation _emissive = new("test", "emissive");
    private static readonly ResourceLocation _unlit = new("test", "unlit");
    private static readonly ResourceLocation _recessed = new("test", "recessed");
    private static readonly ResourceLocation _flat = new("test", "flat");
    private static readonly ResourceLocation _banded = new("test", "banded");
    private static readonly ResourceLocation _uniform = new("test", "uniform");
    private static readonly ResourceLocation _capped = new("test", "capped");
    private static readonly ResourceLocation _bottomOnly = new("test", "bottom_only");

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenABlockEmitsFully_ShouldRaiseItsFaceByTheBlockEmissionLuminance(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(
            device,
            [new(_emissive, CreateWhiteMaterial(FullEmission)), new(_unlit, CreateWhiteMaterial(NoEmission))]);
        scene.MakeFramesRepeatable();
        scene.SunElevationDegrees = NightElevationDegrees;

        var emitting = CaptureBlock(scene, _emissive);
        var unlit = CaptureBlock(scene, _unlit);

        var face = SelectTexels(SyntheticScene.ProjectToPixel(new Vector3(WallFirstX + 0.5f, BlockY + 0.5f, BlockZ)));
        var raise = CalculateMeanChannel(emitting.SceneColor, face) - (CalculateMeanChannel(unlit.SceneColor, face) * emitting.PreExposure / unlit.PreExposure);
        var expected = BlockEmissionLuminance * emitting.PreExposure;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Emission raises the face by {raise:G6}, expected {expected:G6}."));
        raise.Should().BeApproximately(expected, expected * EmissionTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenHalfTheMaterialIsRecessed_ShouldShiftTheFaceWithParallax(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device, [new(_recessed, CreateCheckerMaterial(DeepestHeight))]);
        BuildWall(scene, _recessed);

        var (without, with) = CaptureWithAndWithoutParallax(scene);

        var faces = SelectWallTexels();
        var meanDifference = faces.Average(index => CalculateMeanAbsoluteChannel(with[index] - without[index]));
        var relativeDifference = meanDifference / CalculateMeanChannel(without, faces);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Parallax changes the wall by {relativeDifference:P1} of its mean radiance."));
        relativeDifference.Should().BeGreaterThan(MinRelativeParallaxChange);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenTheMaterialIsAtTheSurfaceEverywhere_ShouldDisplayTheSameWithAndWithoutParallax(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device, [new(_flat, CreateCheckerMaterial(SurfaceHeight))]);
        BuildWall(scene, _flat);

        var (without, with) = CaptureWithAndWithoutParallax(scene);

        with.ShouldBeApproximately(without, SceneColorTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenTheFaceEdgesDifferFromTheFaceMiddle_ShouldShadeTheEdgesFromTheEdgeTexels(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var edge = CreateColor(0, 40);
        using var scene = new SyntheticScene(
            device,
            [new(_banded, CreateBandedMaterial(edge, CreateColor(200, 255))), new(_uniform, CreateBandedMaterial(edge, edge))]);
        scene.UseBloom = false;

        var banded = CaptureLongWall(scene, _banded);
        var uniform = CaptureLongWall(scene, _uniform);

        var seams = SelectSeamTexels();
        var uniformMean = CalculateMeanChannel(uniform, seams);
        var largestDifference = seams.Max(index => CalculateMeanAbsoluteChannel(banded[index] - uniform[index]));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"The seams differ by up to {largestDifference:G6} from the uniform wall's mean of {uniformMean:G6}."));
        largestDifference.Should().BeLessThanOrEqualTo(uniformMean * SeamTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenAMaterialDoesNotTileVertically_ShouldShadeTheFaceBottomFromTheBottomRows(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var bottom = CreateColor(40, 90);
        using var scene = new SyntheticScene(
            device,
            [new(_capped, CreateCappedMaterial(CreateColor(190, 255), bottom)), new(_bottomOnly, CreateCappedMaterial(bottom, bottom))]);
        scene.UseBloom = false;
        scene.AdaptedExposureOverride = PhysicalCamera.ExposureFromEv100(_faker.Random.Float(DaylightMinEv100, DaylightMaxEv100));

        var capped = CaptureLongWall(scene, _capped);
        var bottomOnly = CaptureLongWall(scene, _bottomOnly);

        var edges = SelectFaceBottomTexels();
        var bottomOnlyMean = CalculateMeanChannel(bottomOnly, edges);
        var largestDifference = edges.Max(index => CalculateMeanAbsoluteChannel(capped[index] - bottomOnly[index]));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"The face bottoms differ by up to {largestDifference:G6} from the bottom-only wall's mean of {bottomOnlyMean:G6}."));
        largestDifference.Should().BeLessThanOrEqualTo(bottomOnlyMean * SeamTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static SyntheticFrame CaptureBlock(SyntheticScene scene, ResourceLocation block)
    {
        scene.World.SetBlock(WallFirstX, BlockY, BlockZ, block);
        scene.World.GetOrCreateChunk(new(0, -1)).MarkDirty();
        scene.RenderUntilMeshed();
        return scene.CaptureFrame();
    }

    private static void BuildWall(SyntheticScene scene, ResourceLocation block)
    {
        scene.MakeFramesRepeatable();
        for (var x = WallFirstX; x <= WallLastX; x++)
        {
            scene.World.SetBlock(x, BlockY, BlockZ, block);
        }

        scene.World.GetOrCreateChunk(new(0, -1)).MarkDirty();
        scene.RenderUntilMeshed();
    }

    private static Vector4[] CaptureLongWall(SyntheticScene scene, ResourceLocation block)
    {
        scene.MakeFramesRepeatable();
        for (var x = 0; x <= LongWallLastX; x++)
        {
            scene.World.SetBlock(x, BlockY, BlockZ, block);
        }

        scene.World.GetOrCreateChunk(new(0, -1)).MarkDirty();
        scene.RenderUntilMeshed();
        return scene.CaptureFrame().SceneColor;
    }

    private static (Vector4[] Without, Vector4[] With) CaptureWithAndWithoutParallax(SyntheticScene scene)
    {
        scene.Settings.UseParallax = false;
        var without = scene.CaptureFrame().SceneColor;
        scene.Settings.UseParallax = true;
        return (without, scene.CaptureFrame().SceneColor);
    }

    private BlockMaterialImages CreateCheckerMaterial(byte deepHeight)
    {
        var dark = CreateColor(0, 60);
        var bright = CreateColor(190, 255);
        var albedo = new byte[MaterialSize * MaterialSize * 4];
        var normal = new byte[MaterialSize * MaterialSize * 4];
        for (var y = 0; y < MaterialSize; y++)
        {
            for (var x = 0; x < MaterialSize; x++)
            {
                var texel = ((y * MaterialSize) + x) * 4;
                var color = ((x / CheckerCell) + (y / CheckerCell)) % 2 == 0 ? dark : bright;
                color.CopyTo(albedo, texel);
                byte[] height = [128, 128, 255, x < MaterialSize / 2 ? deepHeight : SurfaceHeight];
                height.CopyTo(normal, texel);
            }
        }

        return BlockMaterialImages.Create(new RgbaImage(MaterialSize, MaterialSize, albedo), new RgbaImage(MaterialSize, MaterialSize, normal), null);
    }

    private byte[] CreateColor(byte minimum, byte maximum) =>
        [_faker.Random.Byte(minimum, maximum), _faker.Random.Byte(minimum, maximum), _faker.Random.Byte(minimum, maximum), 255];

    private static BlockMaterialImages CreateWhiteMaterial(byte emission)
    {
        var texels = MaterialSize * MaterialSize;
        byte[] white = [.. Enumerable.Repeat<byte>(255, texels * 4)];
        byte[] specular = [.. Enumerable.Range(0, texels).SelectMany(_ => new byte[] { 77, 10, 0, emission })];
        return BlockMaterialImages.Create(
            new RgbaImage(MaterialSize, MaterialSize, white),
            null,
            new RgbaImage(MaterialSize, MaterialSize, specular));
    }

    private static BlockMaterialImages CreateBandedMaterial(byte[] edge, byte[] middle)
    {
        var albedo = new byte[MaterialSize * MaterialSize * 4];
        for (var y = 0; y < MaterialSize; y++)
        {
            for (var x = 0; x < MaterialSize; x++)
            {
                var color = x < EdgeBandTexels || x >= MaterialSize - EdgeBandTexels ? edge : middle;
                color.CopyTo(albedo, ((y * MaterialSize) + x) * 4);
            }
        }

        return BlockMaterialImages.Create(new RgbaImage(MaterialSize, MaterialSize, albedo), null, null);
    }

    private static BlockMaterialImages CreateCappedMaterial(byte[] top, byte[] bottom)
    {
        var albedo = new byte[MaterialSize * MaterialSize * 4];
        var normal = new byte[MaterialSize * MaterialSize * 4];
        byte[] deepest = [128, 128, 255, DeepestHeight];
        for (var y = 0; y < MaterialSize; y++)
        {
            for (var x = 0; x < MaterialSize; x++)
            {
                var texel = ((y * MaterialSize) + x) * 4;
                (y < MaterialSize / 2 ? top : bottom).CopyTo(albedo, texel);
                deepest.CopyTo(normal, texel);
            }
        }

        return BlockMaterialImages.Create(new RgbaImage(MaterialSize, MaterialSize, albedo), new RgbaImage(MaterialSize, MaterialSize, normal), null) with
        {
            TilesVertically = false
        };
    }

    private static List<int> SelectFaceBottomTexels() =>
        [.. Enumerable.Range(1, LongWallLastX - 1)
            .SelectMany(x => SelectTexels(SyntheticScene.ProjectToPixel(new Vector3(x + 0.5f, BlockY + 1.0f - FaceBottomV, BlockZ))))
            .Distinct()];

    private static List<int> SelectSeamTexels() =>
        [.. Enumerable.Range(1, LongWallLastX)
            .Select(x => SyntheticScene.ProjectToPixel(new Vector3(x, BlockY + 0.5f, BlockZ)))
            .SelectMany(seam => Enumerable.Range(0, SyntheticScene.Width * SyntheticScene.Height)
                .Where(index => MathF.Abs((index % SyntheticScene.Width) + 0.5f - seam.X) <= 0.5f
                    && MathF.Abs((index / SyntheticScene.Width) + 0.5f - seam.Y) <= FaceRadiusPixels))
            .Distinct()];

    private static List<int> SelectWallTexels() =>
        [.. Enumerable.Range(WallFirstX, WallLastX - WallFirstX + 1)
            .SelectMany(x => SelectTexels(SyntheticScene.ProjectToPixel(new Vector3(x + 0.5f, BlockY + 0.5f, BlockZ))))
            .Distinct()];

    private static List<int> SelectTexels(Vector2 center) =>
        [.. Enumerable.Range(0, SyntheticScene.Width * SyntheticScene.Height)
            .Where(index => Vector2.Distance(new Vector2((index % SyntheticScene.Width) + 0.5f, (index / SyntheticScene.Width) + 0.5f), center) <= FaceRadiusPixels)];

    private static float CalculateMeanChannel(IReadOnlyList<Vector4> texels, IReadOnlyList<int> indices) =>
        indices.Average(index => CalculateMeanAbsoluteChannel(texels[index]));

    private static float CalculateMeanAbsoluteChannel(Vector4 texel) => (MathF.Abs(texel.X) + MathF.Abs(texel.Y) + MathF.Abs(texel.Z)) / 3.0f;
}

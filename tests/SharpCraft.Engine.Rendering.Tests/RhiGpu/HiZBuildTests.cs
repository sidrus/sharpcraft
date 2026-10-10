using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.ScreenSpace;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class HiZBuildTests(GpuDeviceFixture fixture)
{
    private const float SkyFraction = 0.2f;
    private const float DepthTolerance = 1e-6f;

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForAnImageWithAnOddAndAnEvenAxis_ShouldHoldTheNearestDepthOfEachFootprintInEveryMip(GpuBackend backend)
    {
        var odd = (_faker.Random.Int(18, 149) * 2) + 1;
        var even = _faker.Random.Int(19, 150) * 2;
        var size = _faker.Random.Bool() ? new Extent2D(odd, even) : new Extent2D(even, odd);
        var depths = Enumerable.Range(0, size.Width * size.Height)
            .Select(_ => _faker.Random.Bool(SkyFraction) ? 0.0f : _faker.Random.Float())
            .ToArray();
        var device = fixture.GetDevice(backend);
        using var rig = new HiZRig(device);

        var mips = rig.Build(size, depths);

        mips.Should().HaveCount(HiZPyramid.CalculateMipCount(size));
        mips[0].Should().Equal(depths);
        for (var mip = 1; mip < mips.Count; mip++)
        {
            mips[mip].Should().Equal(Reduce(mips[mip - 1], CalculateMipSize(size, mip - 1)), $"mip {mip} reduces mip {mip - 1}");
        }

        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForADrawnDepth_ShouldCopyTheDepthIntoMipZero(GpuBackend backend)
    {
        var size = new Extent2D(_faker.Random.Int(16, 64), _faker.Random.Int(16, 64));
        var depth = _faker.Random.Float(0.05f, 0.95f);
        var device = fixture.GetDevice(backend);
        using var rig = new HiZRig(device);

        var mips = rig.BuildFromDepthQuad(size, depth);

        mips[0].Should().AllSatisfy(texel => texel.Should().BeApproximately(depth, DepthTolerance));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static Extent2D CalculateMipSize(Extent2D size, int mip) => new(Math.Max(1, size.Width >> mip), Math.Max(1, size.Height >> mip));

    private static float[] Reduce(float[] source, Extent2D sourceSize)
    {
        var size = new Extent2D(Math.Max(1, sourceSize.Width >> 1), Math.Max(1, sourceSize.Height >> 1));
        var reduced = new float[size.Width * size.Height];
        for (var y = 0; y < size.Height; y++)
        {
            for (var x = 0; x < size.Width; x++)
            {
                var nearest = 0.0f;
                for (var sy = 2 * y; sy <= LastSourceTexel(y, size.Height, sourceSize.Height); sy++)
                {
                    for (var sx = 2 * x; sx <= LastSourceTexel(x, size.Width, sourceSize.Width); sx++)
                    {
                        nearest = MathF.Max(nearest, source[(sy * sourceSize.Width) + sx]);
                    }
                }

                reduced[(y * size.Width) + x] = nearest;
            }
        }

        return reduced;
    }

    private static int LastSourceTexel(int texel, int size, int sourceSize)
    {
        var last = (2 * texel) + 1 + (texel == size - 1 && sourceSize % 2 == 1 ? 1 : 0);
        return Math.Min(last, sourceSize - 1);
    }
}

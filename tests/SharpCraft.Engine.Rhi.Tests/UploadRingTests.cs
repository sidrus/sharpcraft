using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Engine.Rhi.Tests;

public class UploadRingTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void BeginFrame_AfterEverySliceWasUsed_ShouldWrapToTheFirstSlice()
    {
        var sliceSize = _faker.Random.Long(1024, 65536);
        var sliceCount = _faker.Random.Int(2, 4);
        var ring = new UploadRing(sliceSize, sliceCount);
        for (var frame = 0; frame < sliceCount; frame++)
        {
            ring.BeginFrame((ulong)frame + 1, (ulong)frame);
            ring.Allocate(_faker.Random.Int(1, 512), 1);
        }

        ring.BeginFrame((ulong)sliceCount + 1, (ulong)sliceCount);
        var offset = ring.Allocate(_faker.Random.Int(1, 512), 1);

        offset.Should().Be(0);
    }

    [Fact]
    public void Allocate_WhenCursorIsUnaligned_ShouldRoundTheOffsetUpToTheAlignment()
    {
        var alignment = 1 << _faker.Random.Int(2, 8);
        var alignedBlocks = _faker.Random.Int(0, 8);
        var ring = new UploadRing(65536, _faker.Random.Int(2, 4));
        ring.BeginFrame(1, 0);
        ring.Allocate(alignedBlocks * alignment + _faker.Random.Int(1, alignment - 1), 1);

        var offset = ring.Allocate(_faker.Random.Int(1, 512), alignment);

        offset.Should().Be((alignedBlocks + 1) * alignment);
    }

    [Fact]
    public void MeasureSpace_WhenTheCursorIsUnaligned_ShouldReturnTheBytesPastTheAlignedCursor()
    {
        var alignment = 1 << _faker.Random.Int(2, 8);
        var alignedBlocks = _faker.Random.Int(0, 8);
        var sliceSize = _faker.Random.Long(4096, 65536);
        var ring = new UploadRing(sliceSize, _faker.Random.Int(2, 4));
        ring.BeginFrame(1, 0);
        ring.Allocate(alignedBlocks * alignment + _faker.Random.Int(1, alignment - 1), 1);

        var space = ring.MeasureSpace(alignment);

        space.Should().Be(sliceSize - ((alignedBlocks + 1) * alignment));
    }

    [Fact]
    public void MeasureSpace_WhenTheAlignedCursorIsPastTheSlice_ShouldReturnZero()
    {
        var alignment = 1 << _faker.Random.Int(4, 8);
        var sliceSize = alignment * _faker.Random.Int(2, 16);
        var ring = new UploadRing(sliceSize, _faker.Random.Int(2, 4));
        ring.BeginFrame(1, 0);
        ring.Allocate(sliceSize - _faker.Random.Int(1, alignment - 1), 1);

        var space = ring.MeasureSpace(alignment);

        space.Should().Be(0);
    }

    [Fact]
    public void BeginFrame_WhenTheSliceFenceIsPending_ShouldThrowUploadSlicePendingException()
    {
        var sliceCount = _faker.Random.Int(2, 4);
        var ring = new UploadRing(65536, sliceCount);
        var firstSignal = _faker.Random.ULong(1, 1000);
        for (var frame = 0; frame < sliceCount; frame++)
        {
            ring.BeginFrame(firstSignal + (ulong)frame, 0);
        }

        var beginFrame = () => ring.BeginFrame(firstSignal + (ulong)sliceCount, firstSignal - 1);

        var thrown = beginFrame.Should().Throw<UploadSlicePendingException>().Which;
        (thrown.Slice, thrown.PendingFenceValue).Should().Be((0, firstSignal));
    }

    [Fact]
    public void Allocate_WhenTheSliceIsFull_ShouldThrowUploadRingExhaustedException()
    {
        var sliceSize = _faker.Random.Int(1024, 65536);
        var used = _faker.Random.Int(1, sliceSize - 1);
        var requested = _faker.Random.Int(sliceSize - used + 1, sliceSize);
        var ring = new UploadRing(sliceSize, _faker.Random.Int(2, 4));
        ring.BeginFrame(1, 0);
        ring.Allocate(used, 1);

        var allocate = () => ring.Allocate(requested, 1);

        var thrown = allocate.Should().Throw<UploadRingExhaustedException>().Which;
        (thrown.Requested, thrown.Available).Should().Be((requested, sliceSize - used));
    }

    [Fact]
    public void Allocate_WhenAlignmentIsNotAPowerOfTwo_ShouldThrowArgumentException()
    {
        var power = 1 << _faker.Random.Int(2, 8);
        var alignment = power + _faker.Random.Int(1, power - 1);
        var ring = new UploadRing(65536, _faker.Random.Int(2, 4));
        ring.BeginFrame(1, 0);

        var allocate = () => ring.Allocate(_faker.Random.Int(1, 512), alignment);

        allocate.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Allocate_BeforeTheFirstBeginFrame_ShouldThrowInvalidOperationException()
    {
        var ring = new UploadRing(65536, _faker.Random.Int(2, 4));

        var allocate = () => ring.Allocate(_faker.Random.Int(1, 512), 1);

        allocate.Should().Throw<InvalidOperationException>();
    }
}

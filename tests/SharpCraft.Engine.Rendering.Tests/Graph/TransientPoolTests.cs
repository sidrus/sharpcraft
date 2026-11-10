using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

public class TransientPoolTests
{
    private readonly Faker _faker = new();
    private readonly List<TextureHandle> _destroyed = [];
    private readonly int _maxIdleFrames;
    private readonly TransientPool<TextureDesc, TextureHandle> _pool;
    private uint _created;

    public TransientPoolTests()
    {
        _maxIdleFrames = _faker.Random.Int(1, 8);
        _pool = new TransientPool<TextureDesc, TextureHandle>(_ => CreateTexture(), _destroyed.Add, _maxIdleFrames);
    }

    [Fact]
    public void Acquire_WhenTheNextFrameAsksForTheSameDescriptor_ShouldReturnTheSameResource()
    {
        var desc = GraphFakes.TextureDescs.Generate();
        _pool.BeginFrame();
        var first = _pool.Acquire(desc);
        _pool.BeginFrame();

        var second = _pool.Acquire(desc with { });

        second.Should().Be(first);
    }

    [Fact]
    public void Acquire_WhenOneFrameAsksForADescriptorTwice_ShouldReturnDifferentResources()
    {
        var desc = GraphFakes.TextureDescs.Generate();
        _pool.BeginFrame();
        var first = _pool.Acquire(desc);

        var second = _pool.Acquire(desc);

        second.Should().NotBe(first);
    }

    [Fact]
    public void Acquire_WhenTheDescriptorDiffers_ShouldCreateANewResource()
    {
        var desc = GraphFakes.TextureDescs.Generate();
        _pool.BeginFrame();
        var first = _pool.Acquire(desc);
        _pool.BeginFrame();

        var second = _pool.Acquire(desc with { Width = desc.Width + 1 });

        second.Should().NotBe(first);
    }

    [Fact]
    public void Acquire_WhenIdleForMaxIdleFrames_ShouldReuseTheResource()
    {
        var desc = GraphFakes.TextureDescs.Generate();
        _pool.BeginFrame();
        var first = _pool.Acquire(desc);
        for (var frame = 0; frame < _maxIdleFrames; frame++)
        {
            _pool.BeginFrame();
        }

        var second = _pool.Acquire(desc);

        second.Should().Be(first);
    }

    [Fact]
    public void BeginFrame_WhenAResourceIsUnusedForMoreThanMaxIdleFrames_ShouldDestroyIt()
    {
        var keptDesc = GraphFakes.TextureDescs.Generate();
        _pool.BeginFrame();
        var stale = _pool.Acquire(keptDesc with { Width = keptDesc.Width + 1 });
        _pool.Acquire(keptDesc);

        for (var frame = 0; frame <= _maxIdleFrames; frame++)
        {
            _pool.BeginFrame();
            _pool.Acquire(keptDesc);
        }

        _destroyed.Should().Equal(stale);
    }

    [Fact]
    public void DestroyAll_WhenCalledTwice_ShouldDestroyEveryResourceOnce()
    {
        _pool.BeginFrame();
        var idle = _pool.Acquire(GraphFakes.TextureDescs.Generate());
        _pool.BeginFrame();
        var inUse = _pool.Acquire(GraphFakes.TextureDescs.Generate());

        _pool.DestroyAll();
        _pool.DestroyAll();

        _destroyed.Should().BeEquivalentTo([idle, inUse]);
    }

    [Fact]
    public void Acquire_WhenEveryFrameReacquiresTheSameDescriptors_ShouldNotAllocate()
    {
        var descs = GraphFakes.TextureDescs.Generate(_faker.Random.Int(1, 8));
        AcquireFrame(descs);
        AcquireFrame(descs);

        var before = GC.GetAllocatedBytesForCurrentThread();
        AcquireFrame(descs);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.Should().Be(0);
    }

    private void AcquireFrame(List<TextureDesc> descs)
    {
        _pool.BeginFrame();
        foreach (var desc in descs)
        {
            _pool.Acquire(desc);
        }
    }

    private TextureHandle CreateTexture()
    {
        _created++;
        return new TextureHandle(_created, 1);
    }
}

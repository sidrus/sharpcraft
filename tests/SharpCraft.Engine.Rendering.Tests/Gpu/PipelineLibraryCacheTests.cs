using System.Text.Json;
using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

public sealed class PipelineLibraryCacheTests : IDisposable
{
    private static readonly JsonSerializerOptions _manifestOptions = new(JsonSerializerDefaults.Web);

    private readonly Faker _faker = new();
    private readonly string _shaderRoot = Directory.CreateTempSubdirectory("sharpcraft-pipelines-").FullName;
    private readonly List<object> _manifestEntries = [];
    private readonly IGpuDevice _device = Substitute.For<IGpuDevice>();
    private readonly Dictionary<PipelineHandle, GraphicsPipelineDesc> _graphicsPipelines = [];
    private readonly Dictionary<PipelineHandle, ComputePipelineDesc> _computePipelines = [];
    private readonly List<PipelineHandle> _released = [];
    private uint _nextIndex;

    public PipelineLibraryCacheTests()
    {
        _device
            .CreateGraphicsPipeline(Arg.Any<GraphicsPipelineDesc>(), Arg.Any<string>())
            .Returns(call => CreateHandle(_graphicsPipelines, call[0] as GraphicsPipelineDesc ?? throw new ArgumentNullException(nameof(call))));
        _device
            .CreateComputePipeline(Arg.Any<ComputePipelineDesc>(), Arg.Any<string>())
            .Returns(call => CreateHandle(_computePipelines, call[0] as ComputePipelineDesc ?? throw new ArgumentNullException(nameof(call))));
        _device
            .When(device => device.Release(Arg.Any<PipelineHandle>()))
            .Do(call => _released.Add(call.Arg<PipelineHandle>()));
    }

    public void Dispose() => Directory.Delete(_shaderRoot, true);

    [Fact]
    public void Get_WhenKeysAreEqual_ShouldReturnTheCachedPipeline()
    {
        var key = CreateGraphicsKey(AddShader(ShaderStage.Vertex), AddShader(ShaderStage.Pixel));
        using var pipelines = CreateLibrary();

        var first = pipelines.Get(key);
        var second = pipelines.Get(key with { });

        second.Should().Be(first);
        _graphicsPipelines.Keys.Should().Equal(first);
    }

    [Fact]
    public void Get_WhenColorFormatIsUnknown_ShouldCreateADepthOnlyPipeline()
    {
        var key = CreateGraphicsKey(AddShader(ShaderStage.Vertex), AddShader(ShaderStage.Pixel)) with { ColorFormat = Format.Unknown };
        using var pipelines = CreateLibrary();

        var pipeline = pipelines.Get(key);

        _graphicsPipelines[pipeline].ColorFormats.Should().BeEmpty();
    }

    [Fact]
    public void Get_WhenColorFormatIsKnown_ShouldCreateOneColorAttachmentOfThatFormat()
    {
        var format = _faker.PickRandom(Enum.GetValues<Format>().Where(format => format != Format.Unknown));
        var key = CreateGraphicsKey(AddShader(ShaderStage.Vertex), AddShader(ShaderStage.Pixel)) with { ColorFormat = format };
        using var pipelines = CreateLibrary();

        var pipeline = pipelines.Get(key);

        _graphicsPipelines[pipeline].ColorFormats.Should().Equal(format);
    }

    [Fact]
    public void Get_WhenSecondColorFormatIsKnown_ShouldCreateBothColorAttachmentsInOrder()
    {
        Format[] formats = [.. _faker.PickRandom(Enum.GetValues<Format>().Where(format => format != Format.Unknown), 2)];
        var key = CreateGraphicsKey(AddShader(ShaderStage.Vertex), AddShader(ShaderStage.Pixel)) with
        {
            ColorFormat = formats[0],
            SecondColorFormat = formats[1]
        };
        using var pipelines = CreateLibrary();

        var pipeline = pipelines.Get(key);

        _graphicsPipelines[pipeline].ColorFormats.Should().Equal(formats);
    }

    [Fact]
    public void Get_WhenReplacementIsPending_ShouldReturnThePreviousPipeline()
    {
        var pixelShader = AddShader(ShaderStage.Pixel);
        var key = CreateGraphicsKey(AddShader(ShaderStage.Vertex), pixelShader);
        using var pipelines = CreateLibrary();
        var previous = pipelines.Get(key);

        pipelines.Replace(pixelShader, CreateBytecode());

        pipelines.Get(key).Should().Be(previous);
    }

    [Fact]
    public void ApplyPendingReplacements_WhenShaderIsReplaced_ShouldRebuildOnlyThePipelinesUsingIt()
    {
        var vertexShader = AddShader(ShaderStage.Vertex);
        var replacedShader = AddShader(ShaderStage.Pixel);
        var replacedKey = CreateGraphicsKey(vertexShader, replacedShader);
        var untouchedKey = CreateGraphicsKey(vertexShader, AddShader(ShaderStage.Pixel));
        var replacement = CreateBytecode();
        using var pipelines = CreateLibrary();
        var previous = pipelines.Get(replacedKey);
        var untouched = pipelines.Get(untouchedKey);

        pipelines.Replace(replacedShader, replacement);
        pipelines.ApplyPendingReplacements();
        var rebuilt = pipelines.Get(replacedKey);

        rebuilt.Should().NotBe(previous);
        _graphicsPipelines[rebuilt].Pixel.Should().Be(replacement);
        pipelines.Get(untouchedKey).Should().Be(untouched);
        _released.Should().Equal(previous);
    }

    [Fact]
    public void ApplyPendingReplacements_WhenVertexShaderIsShared_ShouldRebuildEveryPipelineUsingIt()
    {
        var vertexShader = AddShader(ShaderStage.Vertex);
        var firstKey = CreateGraphicsKey(vertexShader, AddShader(ShaderStage.Pixel));
        var secondKey = CreateGraphicsKey(vertexShader, AddShader(ShaderStage.Pixel));
        var replacement = CreateBytecode();
        using var pipelines = CreateLibrary();
        PipelineHandle[] previous = [pipelines.Get(firstKey), pipelines.Get(secondKey)];

        pipelines.Replace(vertexShader, replacement);
        pipelines.ApplyPendingReplacements();

        _graphicsPipelines[pipelines.Get(firstKey)].Vertex.Should().Be(replacement);
        _graphicsPipelines[pipelines.Get(secondKey)].Vertex.Should().Be(replacement);
        _released.Should().BeEquivalentTo(previous);
    }

    [Fact]
    public void ApplyPendingReplacements_WhenShaderIsReplacedTwice_ShouldUseTheLatestBytecode()
    {
        var pixelShader = AddShader(ShaderStage.Pixel);
        var key = CreateGraphicsKey(AddShader(ShaderStage.Vertex), pixelShader);
        var latest = CreateBytecode();
        using var pipelines = CreateLibrary();
        pipelines.Get(key);

        pipelines.Replace(pixelShader, CreateBytecode());
        pipelines.Replace(pixelShader, latest);
        pipelines.ApplyPendingReplacements();

        _graphicsPipelines[pipelines.Get(key)].Pixel.Should().Be(latest);
        _graphicsPipelines.Should().HaveCount(2);
    }

    [Fact]
    public void ApplyPendingReplacements_WhenNothingIsPending_ShouldKeepTheCachedPipeline()
    {
        var key = CreateGraphicsKey(AddShader(ShaderStage.Vertex), AddShader(ShaderStage.Pixel));
        using var pipelines = CreateLibrary();
        var cached = pipelines.Get(key);

        pipelines.ApplyPendingReplacements();

        pipelines.Get(key).Should().Be(cached);
        _released.Should().BeEmpty();
    }

    [Fact]
    public void ApplyPendingReplacements_WhenComputeShaderIsReplaced_ShouldRebuildItsPipeline()
    {
        var computeShader = AddShader(ShaderStage.Compute);
        var key = new ComputePipelineKey(computeShader);
        var replacement = CreateBytecode();
        using var pipelines = CreateLibrary();
        var previous = pipelines.Get(key);

        pipelines.Replace(computeShader, replacement);
        pipelines.ApplyPendingReplacements();

        _computePipelines[pipelines.Get(key)].Compute.Should().Be(replacement);
        _released.Should().Equal(previous);
    }

    [Fact]
    public void Get_WhenShaderWasReplacedBeforeTheFirstRequest_ShouldCreateThePipelineFromTheReplacement()
    {
        var pixelShader = AddShader(ShaderStage.Pixel);
        var key = CreateGraphicsKey(AddShader(ShaderStage.Vertex), pixelShader);
        var replacement = CreateBytecode();
        using var pipelines = CreateLibrary();

        pipelines.Replace(pixelShader, replacement);
        pipelines.ApplyPendingReplacements();

        _graphicsPipelines[pipelines.Get(key)].Pixel.Should().Be(replacement);
    }

    [Fact]
    public void Dispose_WhenPipelinesWereCreated_ShouldReleaseEveryPipeline()
    {
        var vertexShader = AddShader(ShaderStage.Vertex);
        var graphicsKey = CreateGraphicsKey(vertexShader, AddShader(ShaderStage.Pixel));
        var computeKey = new ComputePipelineKey(AddShader(ShaderStage.Compute));
        var pipelines = CreateLibrary();
        PipelineHandle[] created = [pipelines.Get(graphicsKey), pipelines.Get(computeKey)];

        pipelines.Dispose();

        _released.Should().BeEquivalentTo(created);
    }

    private PipelineHandle CreateHandle<TDesc>(Dictionary<PipelineHandle, TDesc> pipelines, TDesc desc)
    {
        var handle = new PipelineHandle(_nextIndex++, 1);
        pipelines[handle] = desc;
        return handle;
    }

    private string AddShader(ShaderStage stage)
    {
        var name = $"{_faker.Random.AlphaNumeric(12)}_{stage}";
        var entryPoint = _faker.Random.AlphaNumeric(8);
        _manifestEntries.Add(new { name, source = _faker.System.FilePath(), entryPoint, stage = stage.ToString(), defines = Array.Empty<string>() });
        var directory = Directory.CreateDirectory(Path.Combine(_shaderRoot, "Dxil"));
        File.WriteAllBytes(Path.Combine(directory.FullName, $"{name}.dxil"), _faker.Random.Bytes(_faker.Random.Int(4, 64)));
        return name;
    }

    private PipelineLibrary CreateLibrary()
    {
        File.WriteAllText(Path.Combine(_shaderRoot, "shaders.json"), JsonSerializer.Serialize(new { shaders = _manifestEntries }, _manifestOptions));
        return new PipelineLibrary(_device, new ShaderLibrary(_shaderRoot, GpuBackend.D3D12));
    }

    private GraphicsPipelineKey CreateGraphicsKey(string vertexShader, string pixelShader) => new(
        vertexShader,
        pixelShader,
        _faker.PickRandom<Format>(),
        _faker.PickRandom<CullMode>(),
        _faker.PickRandom<BlendMode>(),
        null);

    private ShaderBytecode CreateBytecode() => new(_faker.Random.Bytes(_faker.Random.Int(4, 64)), _faker.Random.AlphaNumeric(8));
}

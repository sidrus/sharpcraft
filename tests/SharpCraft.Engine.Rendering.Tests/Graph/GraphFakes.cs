using Bogus;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Graph;

internal static class GraphFakes
{
    public static readonly Faker<TextureDesc> TextureDescs = new Faker<TextureDesc>()
        .CustomInstantiator(faker => new TextureDesc(
            faker.Random.Int(64, 2048),
            faker.Random.Int(64, 2048),
            1,
            faker.PickRandom(Format.Rgba8Unorm, Format.Rgba16Float, Format.Rgba32Float),
            TextureUsage.RenderTarget | TextureUsage.ShaderResource | TextureUsage.UnorderedAccess));

    public static readonly Faker<BufferDesc> BufferDescs = new Faker<BufferDesc>()
        .CustomInstantiator(faker => new BufferDesc(
            faker.Random.Long(256, 1 << 20),
            faker.PickRandom(4, 8, 16),
            BufferUsage.ShaderResource | BufferUsage.UnorderedAccess,
            MemoryKind.DeviceLocal));

    public static TextureDesc CreateDepthArray(int layers) =>
        TextureDescs.Generate() with { Format = Format.D32Float, Usage = TextureUsage.DepthStencil | TextureUsage.ShaderResource, ArrayLayers = layers };
}

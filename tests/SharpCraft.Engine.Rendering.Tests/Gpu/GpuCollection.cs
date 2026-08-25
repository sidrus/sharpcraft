namespace SharpCraft.Engine.Rendering.Tests.Gpu;

/// <summary>Serializes every GPU test onto the single OpenGL context, which is not thread safe.</summary>
[CollectionDefinition("gpu", DisableParallelization = true)]
public sealed class GpuCollection : ICollectionFixture<GlContextFixture>
{
}

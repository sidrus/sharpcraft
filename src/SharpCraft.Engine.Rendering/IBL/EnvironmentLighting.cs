using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using RhiTextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.IBL;

/// <summary>
/// Owns the image-based lighting textures and records the compute bake that captures the frame's sky-view LUT into an environment cube,
/// builds its mips, and convolves the diffuse irradiance cube, the GGX-prefiltered specular cube, and the DFG lookup table.
/// </summary>
public sealed class EnvironmentLighting : IDisposable
{
    /// <summary>
    /// The number of prefiltered specular mips. Mip <c>m</c> is filtered for roughness <c>m / (PrefilterMipCount - 1)</c>.
    /// </summary>
    public const int PrefilterMipCount = 5;

    private const int EnvironmentSize = 128;
    private const int EnvironmentMipCount = 8;
    private const int IrradianceSize = 32;
    private const int PrefilterSize = 128;
    private const int DfgSize = 256;
    private const int GroupSize = 8;
    private const int Faces = TextureDescValidator.CubeFaces;
    private const Format TextureFormat = Format.Rgba16Float;
    private const TextureUsage Usage = TextureUsage.ShaderResource | TextureUsage.UnorderedAccess;
    private const BarrierSync ReadSync = BarrierSync.PixelShading | BarrierSync.ComputeShading;

    private static readonly float _irradianceSourceMip = MathF.Log2(EnvironmentSize / IrradianceSize);
    private static readonly ComputePipelineKey _skyCapture = new("ibl_sky_capture_cs");
    private static readonly ComputePipelineKey _downsample = new("ibl_downsample_cs");
    private static readonly ComputePipelineKey _irradiance = new("ibl_irradiance_cs");
    private static readonly ComputePipelineKey _prefilter = new("ibl_prefilter_cs");
    private static readonly ComputePipelineKey _dfg = new("ibl_dfg_cs");
    private static readonly SubresourceRange _environmentRange = new(0, EnvironmentMipCount, 0, Faces);
    private static readonly SubresourceRange _irradianceRange = new(0, 1, 0, Faces);
    private static readonly SubresourceRange _prefilterRange = new(0, PrefilterMipCount, 0, Faces);
    private static readonly SubresourceRange _dfgRange = new(0, 1);

    private static readonly TextureBarrier _undefinedToWrite = new(
        default,
        BarrierSync.None,
        BarrierSync.ComputeShading,
        BarrierAccess.NoAccess,
        BarrierAccess.UnorderedAccess,
        RhiTextureLayout.Undefined,
        RhiTextureLayout.UnorderedAccess,
        default,
        Discard: true);

    private static readonly TextureBarrier _readToWrite = new(
        default,
        ReadSync,
        BarrierSync.ComputeShading,
        BarrierAccess.ShaderResource,
        BarrierAccess.UnorderedAccess,
        RhiTextureLayout.ShaderResource,
        RhiTextureLayout.UnorderedAccess,
        default,
        Discard: false);

    private static readonly TextureBarrier _writeToBakeRead = new(
        default,
        BarrierSync.ComputeShading,
        BarrierSync.ComputeShading,
        BarrierAccess.UnorderedAccess,
        BarrierAccess.ShaderResource,
        RhiTextureLayout.UnorderedAccess,
        RhiTextureLayout.ShaderResource,
        default,
        Discard: false);

    private static readonly TextureBarrier _writeToRead = _writeToBakeRead with { SyncAfter = ReadSync };

    private static readonly TextureBarrier _bakeReadToRead = _writeToRead with
    {
        AccessBefore = BarrierAccess.ShaderResource,
        LayoutBefore = RhiTextureLayout.ShaderResource
    };

    private readonly IGpuDevice _device;
    private readonly PipelineLibrary _pipelines;
    private readonly IblBakeSchedule _schedule = new();
    private readonly TextureHandle _environment;
    private readonly TextureHandle _irradianceCube;
    private readonly TextureHandle _prefilterCube;
    private readonly TextureHandle _dfgLut;
    private readonly BindlessIndex _environmentRead;
    private readonly BindlessIndex[] _environmentMipReads;
    private readonly BindlessIndex[] _environmentMipWrites;
    private readonly BindlessIndex _irradianceWrite;
    private readonly BindlessIndex[] _prefilterMipWrites;
    private readonly BindlessIndex _dfgWrite;
    private bool _dfgBaked;
    private bool _baked;
    private IblBakeInputs? _pending;

    /// <summary>
    /// Creates the four textures and every view the bake and the shading passes use.
    /// </summary>
    public EnvironmentLighting(IGpuDevice device, PipelineLibrary pipelines)
    {
        _device = device;
        _pipelines = pipelines;
        _environment = CreateCube(EnvironmentSize, EnvironmentMipCount, "IBL environment");
        _irradianceCube = CreateCube(IrradianceSize, 1, "IBL irradiance");
        _prefilterCube = CreateCube(PrefilterSize, PrefilterMipCount, "IBL prefiltered specular");
        _dfgLut = device.CreateTexture(new TextureDesc(DfgSize, DfgSize, 1, TextureFormat, Usage), "IBL DFG");

        _environmentRead = CreateCubeRead(_environment, EnvironmentMipCount);
        _environmentMipReads = [.. Enumerable.Range(0, EnvironmentMipCount - 1).Select(mip => device.CreateShaderResourceView(_environment, CreateArrayView(mip)))];
        _environmentMipWrites = [.. Enumerable.Range(0, EnvironmentMipCount).Select(mip => device.CreateUnorderedAccessView(_environment, CreateArrayView(mip)))];
        Irradiance = CreateCubeRead(_irradianceCube, 1);
        _irradianceWrite = device.CreateUnorderedAccessView(_irradianceCube, CreateArrayView(0));
        Prefilter = CreateCubeRead(_prefilterCube, PrefilterMipCount);
        _prefilterMipWrites = [.. Enumerable.Range(0, PrefilterMipCount).Select(mip => device.CreateUnorderedAccessView(_prefilterCube, CreateArrayView(mip)))];
        Dfg = device.CreateShaderResourceView(_dfgLut, new TextureViewDesc(TextureFormat, 0, 1));
        _dfgWrite = device.CreateUnorderedAccessView(_dfgLut, new TextureViewDesc(TextureFormat, 0, 1));
    }

    /// <summary>
    /// The heap index of the cube view over the diffuse irradiance.
    /// </summary>
    public BindlessIndex Irradiance { get; }

    /// <summary>
    /// The heap index of the cube view over every mip of the prefiltered specular environment.
    /// </summary>
    public BindlessIndex Prefilter { get; }

    /// <summary>
    /// The heap index of the view over the DFG lookup table, indexed by (N dot V, roughness).
    /// </summary>
    public BindlessIndex Dfg { get; }

    /// <summary>
    /// The pre-exposure the cubes hold once the scheduled bake is recorded, or 0 before the first bake is scheduled.
    /// </summary>
    public float BakedPreExposure { get; private set; }

    /// <summary>
    /// Schedules a bake of the cubes with these inputs when the sun has moved about 1 degree since the last bake, and sets
    /// <see cref="BakedPreExposure"/> to the inputs' pre-exposure when it does.
    /// </summary>
    public void ScheduleBake(IblBakeInputs inputs)
    {
        if (_schedule.FindBakeDirection(inputs.ToSun) is null)
        {
            return;
        }

        _pending = inputs;
        BakedPreExposure = inputs.PreExposure;
    }

    /// <summary>
    /// Records the DFG bake on the first call, and the sky capture, environment mips, irradiance, and prefilter of the scheduled bake, if any.
    /// Every texture ends in the shader-resource layout, readable by pixel and compute shaders.
    /// Call outside a rendering scope, between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    /// <param name="commands">The command list to record into.</param>
    /// <param name="skyViewIndex">The heap index of this frame's sky-view LUT, readable by compute shaders, which the sky capture samples.</param>
    public void Record(ICommandList commands, uint skyViewIndex)
    {
        if (!_dfgBaked)
        {
            BakeDfg(commands);
            _dfgBaked = true;
        }

        if (_pending is not { } inputs)
        {
            return;
        }

        _pending = null;

        commands.BeginEvent("IBL bake");
        var toWrite = _baked ? _readToWrite : _undefinedToWrite;
        commands.Barrier(
            [],
            [],
            [
                toWrite with { Texture = _environment, Range = _environmentRange },
                toWrite with { Texture = _irradianceCube, Range = _irradianceRange },
                toWrite with { Texture = _prefilterCube, Range = _prefilterRange }
            ]);
        CaptureSky(commands, new IblSkyCaptureConstants { ToSun = inputs.ToSun, SkyViewIndex = skyViewIndex, NightSkyLuminance = inputs.NightSkyLuminance });
        DownsampleEnvironment(commands);
        ConvolveIrradiance(commands);
        PrefilterSpecular(commands);
        commands.Barrier(
            [],
            [],
            [
                _bakeReadToRead with { Texture = _environment, Range = _environmentRange },
                _writeToRead with { Texture = _irradianceCube, Range = _irradianceRange },
                _writeToRead with { Texture = _prefilterCube, Range = _prefilterRange }
            ]);
        commands.EndEvent();
        _baked = true;
    }

    /// <summary>
    /// Releases every view and texture.
    /// </summary>
    public void Dispose()
    {
        _device.Release(_environmentRead);
        foreach (var view in _environmentMipReads.Concat(_environmentMipWrites).Concat(_prefilterMipWrites))
        {
            _device.Release(view);
        }

        _device.Release(Irradiance);
        _device.Release(_irradianceWrite);
        _device.Release(Prefilter);
        _device.Release(Dfg);
        _device.Release(_dfgWrite);
        _device.Release(_environment);
        _device.Release(_irradianceCube);
        _device.Release(_prefilterCube);
        _device.Release(_dfgLut);
    }

    private static int CountGroups(int size) => (size + GroupSize - 1) / GroupSize;

    private static TextureViewDesc CreateArrayView(int mip) => new(TextureFormat, mip, 1, TextureViewDimension.Texture2DArray, 0, Faces);

    private TextureHandle CreateCube(int size, int mipCount, string debugName) =>
        _device.CreateTexture(new TextureDesc(size, size, mipCount, TextureFormat, Usage, TextureDimension.Cube, Faces), debugName);

    private BindlessIndex CreateCubeRead(TextureHandle cube, int mipCount) =>
        _device.CreateShaderResourceView(cube, new TextureViewDesc(TextureFormat, 0, mipCount, TextureViewDimension.Cube, 0, Faces));

    private void BakeDfg(ICommandList commands)
    {
        commands.BeginEvent("IBL DFG");
        commands.Barrier([], [], [_undefinedToWrite with { Texture = _dfgLut, Range = _dfgRange }]);
        commands.SetPipeline(_pipelines.Get(_dfg));
        commands.PushConstants(new IblDfgConstants { OutputIndex = _dfgWrite.Value, Size = DfgSize });
        commands.Dispatch(CountGroups(DfgSize), CountGroups(DfgSize), 1);
        commands.Barrier([], [], [_writeToRead with { Texture = _dfgLut, Range = _dfgRange }]);
        commands.EndEvent();
    }

    private void CaptureSky(ICommandList commands, IblSkyCaptureConstants capture)
    {
        commands.SetPipeline(_pipelines.Get(_skyCapture));
        commands.PushConstants(capture with { OutputIndex = _environmentMipWrites[0].Value, Size = EnvironmentSize });
        commands.Dispatch(CountGroups(EnvironmentSize), CountGroups(EnvironmentSize), Faces);
    }

    private void DownsampleEnvironment(ICommandList commands)
    {
        commands.SetPipeline(_pipelines.Get(_downsample));
        for (var mip = 1; mip < EnvironmentMipCount; mip++)
        {
            var size = EnvironmentSize >> mip;
            commands.Barrier([], [], [_writeToBakeRead with { Texture = _environment, Range = new SubresourceRange(mip - 1, 1, 0, Faces) }]);
            commands.PushConstants(new IblDownsampleConstants
            {
                SourceIndex = _environmentMipReads[mip - 1].Value,
                OutputIndex = _environmentMipWrites[mip].Value,
                Size = (uint)size
            });
            commands.Dispatch(CountGroups(size), CountGroups(size), Faces);
        }

        commands.Barrier([], [], [_writeToBakeRead with { Texture = _environment, Range = new SubresourceRange(EnvironmentMipCount - 1, 1, 0, Faces) }]);
    }

    private void ConvolveIrradiance(ICommandList commands)
    {
        commands.SetPipeline(_pipelines.Get(_irradiance));
        commands.PushConstants(new IblIrradianceConstants
        {
            SourceIndex = _environmentRead.Value,
            OutputIndex = _irradianceWrite.Value,
            Size = IrradianceSize,
            SourceMip = _irradianceSourceMip
        });
        commands.Dispatch(CountGroups(IrradianceSize), CountGroups(IrradianceSize), Faces);
    }

    private void PrefilterSpecular(ICommandList commands)
    {
        commands.SetPipeline(_pipelines.Get(_prefilter));
        for (var mip = 0; mip < PrefilterMipCount; mip++)
        {
            var size = PrefilterSize >> mip;
            commands.PushConstants(new IblPrefilterConstants
            {
                SourceIndex = _environmentRead.Value,
                OutputIndex = _prefilterMipWrites[mip].Value,
                Size = (uint)size,
                Roughness = (float)mip / (PrefilterMipCount - 1),
                SourceResolution = EnvironmentSize
            });
            commands.Dispatch(CountGroups(size), CountGroups(size), Faces);
        }
    }
}

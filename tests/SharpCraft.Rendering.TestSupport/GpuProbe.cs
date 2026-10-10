using System.Numerics;
using SharpCraft.Engine.Rhi;
using SharpCraft.ShaderCompiler;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// Creates probe textures, reads textures back, and compiles probe shaders for one device.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class GpuProbe(IGpuDevice device)
{
    private static readonly ShaderCompilerOptions _compilerOptions = new(
        Path.Combine(AppContext.BaseDirectory, "ProbeShaders"),
        [Path.Combine(AppContext.BaseDirectory, "RenderingShaders")],
        false);

    /// <summary>
    /// The device under test.
    /// </summary>
    public IGpuDevice Device => device;

    /// <summary>
    /// Creates a texture and keeps its description for readback.
    /// </summary>
    /// <param name="desc">The texture description.</param>
    /// <returns>The texture with its description.</returns>
    public ProbeTexture CreateTexture(TextureDesc desc) => new(device.CreateTexture(desc, "Probe texture"), desc);

    /// <summary>
    /// Fills every mip of a texture through upload allocations and <see cref="ICommandList.CopyBufferToTexture"/> in a frame of its own, leaving it in <see cref="TextureState.CopyDest"/>.
    /// Call between frames.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="mips">Each mip's tightly packed rows, starting at mip 0.</param>
    public void WriteTexture(ProbeTexture texture, IReadOnlyList<byte[]> mips) => WriteLayers(texture, [mips]);

    /// <summary>
    /// Fills the mips of each layer of a texture, starting at layer 0, in a frame of its own, leaving it in <see cref="TextureState.CopyDest"/>.
    /// Call between frames.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="layers">Each layer's mips, each mip's tightly packed rows, starting at mip 0.</param>
    public void WriteLayers(ProbeTexture texture, IReadOnlyList<IReadOnlyList<byte[]>> layers)
    {
        var format = texture.Desc.Format;
        var texelSize = TextureCopy.BytesPerPixel(format);
        var commands = device.BeginFrame();
        commands.Barrier([], [], [texture.TransitionTo(TextureState.CopyDest)]);
        for (var layer = 0; layer < layers.Count; layer++)
        {
            var mips = layers[layer];
            for (var mip = 0; mip < mips.Count; mip++)
            {
                var width = Math.Max(1, texture.Desc.Width >> mip);
                var height = Math.Max(1, texture.Desc.Height >> mip);
                var rowBytes = width * texelSize;
                var rowPitch = TextureCopy.RowPitch(format, width);
                var upload = device.AllocateUpload(rowPitch * height, TextureCopy.PlacementAlignment);
                for (var row = 0; row < height; row++)
                {
                    mips[mip]
                        .AsSpan(row * rowBytes, rowBytes)
                        .CopyTo(upload.Span[(row * rowPitch)..]);
                }

                commands.CopyBufferToTexture(upload, texture.Handle, new TextureRegion(mip, 0, 0, width, height, layer));
            }
        }

        device.EndFrame(commands);
    }

    /// <summary>
    /// Copies a region of a texture into a readback buffer in a frame of its own, waits for the device to idle, and decodes the texels.
    /// Call between frames. The texture is left in <see cref="TextureState.CopySource"/>.
    /// </summary>
    /// <param name="texture">The texture.</param>
    /// <param name="region">The region to read.</param>
    /// <returns>The texels in row-major order, as values for float formats and normalized values for 8-bit formats.</returns>
    public Vector4[] ReadTexture(ProbeTexture texture, TextureRegion region)
    {
        var format = texture.Desc.Format;
        var rowPitch = TextureCopy.RowPitch(format, region.Width);
        var texelSize = TextureCopy.BytesPerPixel(format);
        var readback = device.CreateBuffer(new BufferDesc((long)rowPitch * region.Height, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Probe readback");
        var commands = device.BeginFrame();
        if (texture.State != TextureState.CopySource)
        {
            commands.Barrier([], [], [texture.TransitionTo(TextureState.CopySource)]);
        }

        commands.CopyTextureToBuffer(texture.Handle, region, readback);
        device.EndFrame(commands);
        device.WaitIdle();

        var bytes = device.MapBuffer(readback);
        var texels = new Vector4[region.Width * region.Height];
        for (var y = 0; y < region.Height; y++)
        {
            for (var x = 0; x < region.Width; x++)
            {
                texels[(y * region.Width) + x] = TexelDecoder.Decode(bytes.Slice((y * rowPitch) + (x * texelSize), texelSize), format);
            }
        }

        device.Release(readback);
        return texels;
    }

    /// <summary>
    /// Compiles a probe shader from the test output's <c>ProbeShaders</c> directory for the device's backend, with the rendering shader root as an include directory.
    /// </summary>
    /// <param name="entry">The probe shader, with its source relative to <c>ProbeShaders</c>.</param>
    /// <returns>The bytecode.</returns>
    /// <exception cref="InvalidOperationException">The shader failed to compile.</exception>
    public ShaderBytecode CompileShader(ShaderManifestEntry entry)
    {
        var target = device.Backend switch
        {
            GpuBackend.D3D12 => ShaderTarget.Dxil,
            GpuBackend.Vulkan => ShaderTarget.Spirv,
            _ => throw new ArgumentOutOfRangeException(nameof(entry), device.Backend, null)
        };
        using var compiler = new DxcShaderCompiler(_compilerOptions);
        var result = compiler.Compile(entry, target);
        return result.Bytecode
            ?? throw new InvalidOperationException($"Probe shader {entry.Name} failed to compile:{Environment.NewLine}{string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message))}");
    }
}

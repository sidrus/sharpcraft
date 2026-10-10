using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Shaders;
using System.Numerics;

namespace SharpCraft.Engine.Rendering.PostProcessing;

/// <summary>
/// Histogram-based auto-exposure / eye adaptation (research §5.2). Each frame: build a 256-bin
/// log-luminance histogram of the HDR scene in compute, reduce it to a log-average luminance, pick
/// the exposure that maps the scene's average to middle gray, and adapt toward it over real time.
/// The resulting exposure lives in an SSBO the output pass reads and multiplies before tonemap.
/// </summary>
public sealed class AutoExposure : IDisposable
{
    /// <summary>Darkest pre-exposed luminance the histogram can bin, as log2.</summary>
    public const float MinLogLuminance = HistogramExposure.MinLogLuminance;

    /// <summary>Brightest pre-exposed luminance the histogram can bin, as log2.</summary>
    public const float MaxLogLuminance = HistogramExposure.MaxLogLuminance;

    private const float LogLumRange = MaxLogLuminance - MinLogLuminance;

    public const uint ExposureBinding = 5;
    private const uint HistogramBinding = 6;

    private readonly GL _gl;
    private readonly ComputeProgram _build;
    private readonly ComputeProgram _average;
    private readonly ShaderStorageBuffer _exposure;   // binding 5: single adapted float (persists)
    private readonly ShaderStorageBuffer _histogram;  // binding 6: 256 bins
    private bool _disposed;

    public AutoExposure(GL gl)
    {
        _gl = gl;
        _build = new ComputeProgram(gl, Shaders.Shaders.HistogramBuildCompute);
        _average = new ComputeProgram(gl, Shaders.Shaders.HistogramAverageCompute);

        _exposure = new ShaderStorageBuffer(gl, ExposureBinding);
        _exposure.Allocate(sizeof(float));
        _exposure.SetFloat(1.0f); // seed before the first adaptation

        _histogram = new ShaderStorageBuffer(gl, HistogramBinding);
        _histogram.Allocate(256 * sizeof(uint));
        _histogram.Update(new uint[256]); // NamedBufferData leaves contents undefined; zero it
    }

    /// <summary>
    /// Run the histogram + adaptation passes against the rendered HDR color texture. Call after the
    /// main pass and before the output transform.
    /// </summary>
    public void Update(uint hdrTexture, int width, int height,
        float minEv100, float maxEv100, float inversePreExposure, float adaptationRate, float deltaSeconds)
    {
        float timeCoeff = 1.0f - MathF.Exp(-deltaSeconds * adaptationRate);

        _histogram.BindBase();
        _exposure.BindBase();

        // Stage 1: build histogram from the HDR frame.
        _build.Use();
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, hdrTexture);
        _build.SetUniform("hdrTexture", 0);
        _build.SetUniform("minLogLum", MinLogLuminance);
        _build.SetUniform("inverseLogLumRange", 1.0f / LogLumRange);
        _build.SetUniform("dimensions", new Vector2(width, height));
        _build.Dispatch((uint)((width + 15) / 16), (uint)((height + 15) / 16), 1);

        // Stage 2: reduce + adapt.
        _average.Use();
        _average.SetUniform("minLogLum", MinLogLuminance);
        _average.SetUniform("logLumRange", LogLumRange);
        _average.SetUniform("timeCoeff", timeCoeff);
        _average.SetUniform("pixelCount", (float)(width * height));
        _average.SetUniform("inversePreExposure", inversePreExposure);
        _average.SetUniform("minEv100", minEv100);
        _average.SetUniform("maxEv100", maxEv100);
        _average.Dispatch(1, 1, 1);
    }

    /// <summary>Bind the exposure SSBO for the output pass to read.</summary>
    public void BindForOutput() => _exposure.BindBase();

    /// <summary>The adapted gain the output pass applies to the pre-exposed frame.</summary>
    public float ReadDisplayGain()
    {
        _gl.MemoryBarrier(MemoryBarrierMask.BufferUpdateBarrierBit);

        return _exposure.ReadFloat();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _build.Dispose();
        _average.Dispose();
        _exposure.Dispose();
        _histogram.Dispose();
        _disposed = true;
    }
}
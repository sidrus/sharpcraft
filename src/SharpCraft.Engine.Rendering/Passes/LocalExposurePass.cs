namespace SharpCraft.Engine.Rendering.Passes;

/// <summary>
/// Builds the local tone mapping base layer from the resolved HDR scene; the output transform reads
/// it to give each region its own exposure. Skipped entirely when the strength is zero, which
/// leaves the single global exposure in place.
/// </summary>
public sealed class LocalExposurePass(GL gl) : IDisposable
{
    private readonly LocalExposureRenderer _renderer = new(gl);

    public bool Enabled(RenderContext context)
    {
        return context.Exposure.LocalExposureStrength > 0f;
    }

    public void Execute(IWorld world, RenderContext context, RenderTargets targets)
    {
        targets.LocalExposureTexture = _renderer.Render(
            targets.ResolvedScene, context.Camera.ScreenWidth, context.Camera.ScreenHeight);
        targets.LocalExposureMipLevels = _renderer.MipLevels;
    }

    public void Dispose()
    {
        _renderer.Dispose();
    }
}

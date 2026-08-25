using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

/// <summary>Holds one hidden-window OpenGL context so shader conformance tests can read back pixels.</summary>
public sealed class GlContextFixture : IDisposable
{
    private readonly IWindow _window;
    private bool _disposed;

    public GL Gl
    {
        get;
    }

    public GlContextFixture()
    {
        var options = WindowOptions.Default with
        {
            IsVisible = false,
            ShouldSwapAutomatically = false,
            Size = new Vector2D<int>(64, 64),
            API = new GraphicsAPI(
                ContextAPI.OpenGL,
                ContextProfile.Core,
                ContextFlags.ForwardCompatible,
                new APIVersion(4, 6)),
        };

        _window = Window.Create(options);
        _window.Initialize();
        Gl = _window.CreateOpenGL();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Gl.Dispose();
        _window.Dispose();
    }
}

using System.Numerics;
using SharpCraft.Engine.Rendering.Shaders;
using Silk.NET.OpenGL;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

/// <summary>
/// Runs one fragment shader from the shipped shader tree over a floating-point target and reads the
/// result back, so a conformance test can assert on the number the GPU actually produced.
/// </summary>
internal sealed class ShaderProbe : IDisposable
{
    private const string PassthroughVertex = """
        #version 460 core
        uniform vec3 probeDirection = vec3(0.0, 1.0, 0.0);
        out vec2 TexCoords;
        out vec2 TexCoord;
        out vec3 WorldDir;
        out vec3 LocalPos;
        void main()
        {
            vec2 corner = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2));
            TexCoords = corner;
            TexCoord = corner;
            WorldDir = probeDirection;
            LocalPos = probeDirection;
            gl_Position = vec4(corner * 2.0 - 1.0, 0.0, 1.0);
        }
        """;

    private readonly GL _gl;
    private readonly ShaderProgram _program;
    private readonly uint _framebuffer;
    private readonly uint _texture;
    private readonly uint _vertexArray;
    private readonly int _size;
    private bool _disposed;

    public ShaderProbe(GL gl, string shaderRelativePath, int size = 1)
    {
        _gl = gl;
        _size = size;
        _program = new ShaderProgram(gl, PassthroughVertex, LoadFragment(shaderRelativePath));

        _texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, _texture);
        unsafe
        {
            gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.Rgba32f, (uint)size, (uint)size, 0,
                PixelFormat.Rgba, PixelType.Float, null);
        }

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

        _framebuffer = gl.GenFramebuffer();
        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D, _texture, 0);

        var status = gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete)
        {
            throw new InvalidOperationException($"Probe framebuffer incomplete: {status}");
        }

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        _vertexArray = gl.GenVertexArray();
    }

    public uint TextureHandle => _texture;

    public Vector4 Render(Action<ShaderProgram> bindUniforms)
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        _gl.Viewport(0, 0, (uint)_size, (uint)_size);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        _gl.ClearColor(0.0f, 0.0f, 0.0f, 0.0f);
        _gl.Clear(ClearBufferMask.ColorBufferBit);

        _program.Use();
        bindUniforms(_program);

        _gl.BindVertexArray(_vertexArray);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        _gl.Finish();

        var pixels = new float[_size * _size * 4];
        unsafe
        {
            fixed (float* destination = pixels)
            {
                _gl.ReadPixels(0, 0, (uint)_size, (uint)_size, PixelFormat.Rgba, PixelType.Float, destination);
            }
        }

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        return new Vector4(pixels[0], pixels[1], pixels[2], pixels[3]);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _program.Dispose();
        _gl.DeleteFramebuffer(_framebuffer);
        _gl.DeleteTexture(_texture);
        _gl.DeleteVertexArray(_vertexArray);
    }

    private static string LoadFragment(string shaderRelativePath)
    {
        var fullPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Shaders", shaderRelativePath);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException($"Cannot resolve shader directory for {shaderRelativePath}.");
        var preprocessor = new ShaderPreprocessor(path => File.Exists(path) ? File.ReadAllText(path) : null);

        return preprocessor.Process(File.ReadAllText(fullPath), directory);
    }
}

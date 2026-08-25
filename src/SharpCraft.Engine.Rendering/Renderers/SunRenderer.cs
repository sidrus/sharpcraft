using SharpCraft.Engine.Rendering.Shaders;
using System.Numerics;

namespace SharpCraft.Engine.Rendering.Renderers;

public sealed class SunRenderer : IDisposable
{
    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly uint _vao;
    private readonly uint _vbo;

    private const float BillboardDistance = 100.0f;

    public SunRenderer(GL gl)
    {
        _gl = gl;
        _shader = new ShaderProgram(_gl, Shaders.Shaders.SunVertex, Shaders.Shaders.SunFragment);

        _shader.BindUniformBlock("SceneData", 0);

        float[] vertices = {
            -1.0f,  1.0f, 0.0f,
            -1.0f, -1.0f, 0.0f,
             1.0f, -1.0f, 0.0f,
            -1.0f,  1.0f, 0.0f,
             1.0f, -1.0f, 0.0f,
             1.0f,  1.0f, 0.0f
        };

        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();

        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        unsafe
        {
            fixed (float* v = vertices)
            {
                _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(vertices.Length * sizeof(float)), v, BufferUsageARB.StaticDraw);
            }
        }

        _gl.EnableVertexAttribArray(0);
        unsafe
        {
            _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), (void*)0);
        }

        _gl.BindVertexArray(0);
    }

    public void Render(RenderContext context)
    {
        if (context.Lighting.Sun == null || context.Lighting.Sun.Value.IlluminanceLux <= 0)
        {
            return;
        }

        var sunDir = Vector3.Normalize(-context.Lighting.Sun.Value.Direction); // direction TO the sun
        // Cull once the whole disc is below the horizon (the billboard's angular radius is ~0.02)
        // the fragment shader clips it at the horizon line so it rises/sets as a half-disc. Full
        // brightness by horizon level.
        if (sunDir.Y < -0.03f)
        {
            return;
        }

        var elevationFade = Math.Clamp((sunDir.Y + 0.03f) / 0.03f, 0f, 1f);

        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.Disable(EnableCap.CullFace);
        // Reversed-Z: sun disc sits at the far plane (depth 0), occluded by nearer geometry.
        _gl.DepthFunc(DepthFunction.Gequal);

        _shader.Use();

        _shader.SetUniform("sunDir", sunDir);
        _shader.SetUniform("sunColor", context.Lighting.Sun.Value.Color);
        _shader.SetUniform("sunLuminance", MathF.Min(
            Photometry.SunDiskLuminance(context.Lighting.Sun.Value.IlluminanceLux),
            Photometry.HalfPrecisionSceneCeiling));
        _shader.SetUniform("sunElevation", sunDir.Y);
        _shader.SetUniform("elevationFade", elevationFade);
        _shader.SetUniform("sunSize", BillboardDistance * MathF.Tan(Photometry.SunAngularRadiusRadians));

        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 6);

        _gl.DepthFunc(DepthFunction.Greater);
        _gl.Enable(EnableCap.CullFace);
        _gl.Disable(EnableCap.Blend);
    }

    public void Dispose()
    {
        _shader.Dispose();
        _gl.DeleteVertexArray(_vao);
        _gl.DeleteBuffer(_vbo);
    }
}
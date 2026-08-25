using Silk.NET.OpenGL;

namespace SharpCraft.Engine.Rendering.Tests.Gpu;

/// <summary>
/// Builds the constant-radiance environment a furnace test needs: every direction and every mip
/// carries the same value, so a lossless shading path must return exactly that value.
/// </summary>
internal static class UniformEnvironment
{
    public static uint CreateTexture2D(GL gl, float radiance, int size)
    {
        var handle = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, handle);

        var texels = new float[size * size * 4];
        for (var i = 0; i < texels.Length; i += 4)
        {
            texels[i] = radiance;
            texels[i + 1] = radiance;
            texels[i + 2] = radiance;
            texels[i + 3] = 1.0f;
        }

        unsafe
        {
            fixed (float* source = texels)
            {
                gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.Rgba32f, (uint)size, (uint)size, 0,
                    PixelFormat.Rgba, PixelType.Float, source);
            }
        }

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

        return handle;
    }

    public static uint CreateSplitTexture2D(GL gl, float lowerRadiance, float upperRadiance, int size)
    {
        var handle = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, handle);

        var texels = new float[size * size * 4];
        for (var row = 0; row < size; row++)
        {
            var radiance = row < size / 2 ? lowerRadiance : upperRadiance;
            for (var column = 0; column < size; column++)
            {
                var i = ((row * size) + column) * 4;
                texels[i] = radiance;
                texels[i + 1] = radiance;
                texels[i + 2] = radiance;
                texels[i + 3] = 1.0f;
            }
        }

        unsafe
        {
            fixed (float* source = texels)
            {
                gl.TexImage2D(TextureTarget.Texture2D, 0, (int)InternalFormat.Rgba32f, (uint)size, (uint)size, 0,
                    PixelFormat.Rgba, PixelType.Float, source);
            }
        }

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

        return handle;
    }

    public static uint CreateCubemap(GL gl, float radiance, int size, int mipLevels)
    {
        var handle = gl.GenTexture();
        gl.BindTexture(TextureTarget.TextureCubeMap, handle);

        for (var mip = 0; mip < mipLevels; mip++)
        {
            var mipSize = Math.Max(1, size >> mip);
            var texels = new float[mipSize * mipSize * 4];
            for (var i = 0; i < texels.Length; i += 4)
            {
                texels[i] = radiance;
                texels[i + 1] = radiance;
                texels[i + 2] = radiance;
                texels[i + 3] = 1.0f;
            }

            for (var face = 0; face < 6; face++)
            {
                unsafe
                {
                    fixed (float* source = texels)
                    {
                        gl.TexImage2D(
                            TextureTarget.TextureCubeMapPositiveX + face,
                            mip,
                            (int)InternalFormat.Rgba32f,
                            (uint)mipSize,
                            (uint)mipSize,
                            0,
                            PixelFormat.Rgba,
                            PixelType.Float,
                            source);
                    }
                }
            }
        }

        gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureWrapR, (int)TextureWrapMode.ClampToEdge);
        gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureBaseLevel, 0);
        gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMaxLevel, mipLevels - 1);

        return handle;
    }
}

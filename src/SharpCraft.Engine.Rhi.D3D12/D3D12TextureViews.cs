using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// Describes 2D, 2D array, and cube texture views in the resource heap.
/// </summary>
internal static class D3D12TextureViews
{
    /// <summary>
    /// Describes a sampled view, which shaders load as a <c>Texture2D</c>, <c>Texture2DArray</c>, or <c>TextureCube</c>.
    /// </summary>
    public static ShaderResourceViewDescription DescribeShaderResource(TextureViewDesc view)
    {
        var description = new ShaderResourceViewDescription
        {
            Format = D3D12Formats.ToDxgi(view.Format),
            Shader4ComponentMapping = ShaderComponentMapping.Default
        };
        return view.Dimension switch
        {
            TextureViewDimension.Texture2D => description with
            {
                ViewDimension = ShaderResourceViewDimension.Texture2D,
                Texture2D = new Texture2DShaderResourceView
                {
                    MostDetailedMip = (uint)view.MostDetailedMip,
                    MipLevels = (uint)view.MipCount
                }
            },
            TextureViewDimension.Texture2DArray => description with
            {
                ViewDimension = ShaderResourceViewDimension.Texture2DArray,
                Texture2DArray = new Texture2DArrayShaderResourceView
                {
                    MostDetailedMip = (uint)view.MostDetailedMip,
                    MipLevels = (uint)view.MipCount,
                    FirstArraySlice = (uint)view.FirstLayer,
                    ArraySize = (uint)view.LayerCount
                }
            },
            TextureViewDimension.Cube => description with
            {
                ViewDimension = ShaderResourceViewDimension.TextureCube,
                TextureCube = new TextureCubeShaderResourceView
                {
                    MostDetailedMip = (uint)view.MostDetailedMip,
                    MipLevels = (uint)view.MipCount
                }
            },
            _ => throw new ArgumentOutOfRangeException(nameof(view), view.Dimension, null)
        };
    }

    /// <summary>
    /// Describes a storage view of one mip, which shaders load as a <c>RWTexture2D</c> or <c>RWTexture2DArray</c>.
    /// </summary>
    public static UnorderedAccessViewDescription DescribeUnorderedAccess(TextureViewDesc view)
    {
        var description = new UnorderedAccessViewDescription { Format = D3D12Formats.ToDxgi(view.Format) };
        return view.Dimension switch
        {
            TextureViewDimension.Texture2D => description with
            {
                ViewDimension = UnorderedAccessViewDimension.Texture2D,
                Texture2D = new Texture2DUnorderedAccessView { MipSlice = (uint)view.MostDetailedMip }
            },
            TextureViewDimension.Texture2DArray => description with
            {
                ViewDimension = UnorderedAccessViewDimension.Texture2DArray,
                Texture2DArray = new Texture2DArrayUnorderedAccessView
                {
                    MipSlice = (uint)view.MostDetailedMip,
                    FirstArraySlice = (uint)view.FirstLayer,
                    ArraySize = (uint)view.LayerCount
                }
            },
            _ => throw new ArgumentOutOfRangeException(nameof(view), view.Dimension, null)
        };
    }
}

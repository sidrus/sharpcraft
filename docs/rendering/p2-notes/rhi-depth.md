# RHI depth attachments and pipeline release

Depth attachments join the RHI in P2 rather than P3, because P2 terrain needs depth testing. Pipeline release joins at the same time, because shader hot reload replaces pipelines.

## Contract

```csharp
public enum DepthCompare { Greater, GreaterEqual }
public sealed record DepthTest(Format Format, DepthCompare Compare, bool Write);
public sealed record DepthAttachment(TextureHandle Texture, LoadOp Load, StoreOp Store, float ClearDepth);
public sealed record GraphicsPipelineDesc(ShaderBytecode Vertex, ShaderBytecode Pixel, IReadOnlyList<Format> ColorFormats, CullMode Cull, BlendMode Blend, DepthTest? Depth = null);
public sealed record RenderingDesc(IReadOnlyList<ColorAttachment> Colors, Rectangle Area, DepthAttachment? Depth = null);
```

- `TextureUsage` gains `DepthStencil` (32), which binds a texture as a depth attachment.
- `DepthCompare` has only the two reversed-Z comparisons. A greater depth is nearer the camera, and depth clears to 0.
- A pipeline whose `Depth` is null has no depth attachment format and no depth testing. A rendering scope whose `Depth` is null binds no depth attachment.
- `IGpuDevice.Release(PipelineHandle)` invalidates the handle at once and destroys the native pipeline through the `ReleaseQueue` at the next fence value, as the texture and buffer overloads do. A pipeline bound before its release keeps drawing in that frame. Any later use of the handle throws `StaleHandleException`.
- `TextureDescValidator.Validate` runs at the start of `CreateTexture` on both backends. It throws `ArgumentException` for a texture with `DepthStencil` usage whose format is not `D32Float`, which is the only depth attachment format.
- The `D32Float` paragraph under Handles and descriptors becomes this sentence. `D32Float` is the depth attachment format, and a `D32Float` texture is also sampled through the `ShadowCompare` sampler.

## Direct3D 12

| Object | Contents |
|---|---|
| DSV heap | Non-shader-visible heap of 1,024 descriptors with its own `DescriptorAllocator`, for depth-attachment textures. |

- A texture with `DepthStencil` usage gets `ALLOW_DEPTH_STENCIL` and a `D32_FLOAT` DSV at creation, and frees the DSV when its release retires. `D3D12Formats.ToResource` creates such a texture as `R32_TYPELESS`, so the same resource takes the `D32_FLOAT` DSV and `R32_FLOAT` SRVs. A `D32Float` texture without `DepthStencil` usage stays an `R32_FLOAT` resource. Copy footprints for both use `R32_FLOAT`.
- Depth textures start in the `COMMON` layout like every other texture. The first barrier comes from `Undefined` with `Discard`, which initializes the depth compression metadata, and the debug layer accepts both.
- A copy out of a depth-attachment texture covers the whole subresource, because Direct3D 12 does not allow partial copies of depth-stencil resources.
- `BeginRendering` binds the DSV beside the RTVs and clears depth with `ClearDepthStencilView` when `Load` is `Clear`. A texture without `DepthStencil` usage throws `InvalidOperationException`. Depth textures have no optimized clear value, so the info queue also denies `CLEARDEPTHSTENCILVIEW_MISMATCHINGCLEARVALUE`.
- A pipeline with a depth test enables depth, sets `GREATER` or `GREATER_EQUAL`, writes depth with `D3D12_DEPTH_WRITE_MASK_ALL` when `Write` is set and `ZERO` otherwise, and sets `DSVFormat` to `D32_FLOAT`. Without a depth test, depth is disabled and `DSVFormat` is `UNKNOWN`.

## Vulkan

- `DepthStencil` usage adds `DEPTH_STENCIL_ATTACHMENT` to the image, and the texture gets a mip 0 attachment view on the depth aspect, as render targets get one on the color aspect.
- `BeginRendering` fills `pDepthAttachment` with the attachment view in `DEPTH_ATTACHMENT_OPTIMAL`, the load and store operations, and the clear depth.
- A pipeline with a depth test sets `VkPipelineDepthStencilStateCreateInfo` with depth testing on, `COMPARE_OP_GREATER` or `COMPARE_OP_GREATER_OR_EQUAL`, and `depthWriteEnable` from `Write`, and sets `depthAttachmentFormat` to `VK_FORMAT_D32_SFLOAT` in `VkPipelineRenderingCreateInfo`. Without one, the state disables depth testing and the format is `UNDEFINED`.
- The device tracks live pipelines by handle, so disposal destroys only pipelines that were never released.

## Testing

`TextureDescValidator`, `D3D12Formats.ToResource`, and the `D32Float` arm of `TexelDecoder` are unit tested. `TexelDecoder` decodes a `D32Float` texel as the depth in red with opaque alpha. `TextureState.DepthStencilWrite` is the depth-attachment state for probes.

`DepthQuad.hlsl` draws a full-screen triangle at the depth in its pass constants and writes the color in its pass constants. `DepthQuadConstants` mirrors them. `DepthQuadScene` creates an `Rgba8Unorm` color target, a `D32Float` depth target, and a `DepthQuad` pipeline, draws a list of quads in one frame, and reads either target back.

| Test class | Proves |
|---|---|
| `DepthTestTests` | Under `Greater` with writes, a quad at 0.75 after one at 0.25 leaves its color, and a later quad at 0.5 leaves that color unchanged. Under `GreaterEqual`, a quad at exactly the cleared depth draws. Without writes, a passing quad leaves the cleared depth within 1e-6. A quad at a random depth reads back that depth through `CopyTextureToBuffer` within 1e-6. |
| `PipelineReleaseTests` | A pipeline released after `SetPipeline` in a recording frame still draws its color in that frame. `SetPipeline` with the released handle after the fence has passed throws `StaleHandleException` carrying the handle's index and generation. |

# RHI formats and blend modes for P4

## New rows for the top Decisions table

| Topic | Decision | Reason |
|---|---|---|
| Single-channel format | `Format.R16Float` is the one single-channel format. It maps to `DXGI_FORMAT_R16_FLOAT` and `VK_FORMAT_R16_SFLOAT` and takes 2 bytes per texel. | The P4 occlusion and log-luminance targets store one value each, and a 16-bit float holds both ranges at half the bandwidth of a 32-bit channel. |
| Blend modes | `BlendMode` stays a list of named blend states, and `Transmittance` joins it for the volumetric composite. It computes the source times 1 plus the destination times the source alpha, for color and alpha alike. | It is the legacy composite's `glBlendFunc(GL_ONE, GL_SRC_ALPHA)`, which scales the scene by the march's transmittance in alpha and adds the in-scattered light. Each named mode maps to one fixed state per backend, and no pass needs a free-form blend description. |

## RHI, Handles and descriptors

Replace the `Format` row of the enum table.

> \| `Format` \| `Unknown`, `Rgba8Unorm`, `Rgba8UnormSrgb`, `Bgra8Unorm`, `Rgba16Float`, `Rgba32Float`, `D32Float` \|

with

> \| `Format` \| `Unknown`, `Rgba8Unorm`, `Rgba8UnormSrgb`, `Bgra8Unorm`, `Rgba16Float`, `R16Float`, `Rgba32Float`, `D32Float` \|

Replace the `BlendMode` row of the enum table.

> \| `BlendMode` \| `Opaque`, `AlphaBlend` \|

with

> \| `BlendMode` \| `Opaque`, `AlphaBlend`, `Transmittance` \|

Add this passage after the paragraph that starts "`D32Float` is the depth attachment format".

> `R16Float` holds one 16-bit float channel. A `Texture2D<float4>` load of an `R16Float` view returns the value in red, 0 in green and blue, and 1 in alpha on both backends, and a render target clear writes the red channel of the clear color.
>
> `BlendMode.Opaque` overwrites the attachment. `AlphaBlend` computes the source times the source alpha plus the destination times one minus the source alpha for color, and the source plus the destination times one minus the source alpha for alpha. `Transmittance` computes the source plus the destination times the source alpha, for color and alpha alike. `D3D12Device` and `VulkanPipelineFactory` each map every mode in one switch, which throws `ArgumentOutOfRangeException` for a mode it does not know.

## GPU testing

In the `GpuProbe` bullet, replace

> A `D32Float` texel decodes as the depth in red with opaque alpha.

with

> A `D32Float` texel decodes as the depth and an `R16Float` texel as its value, in red with 0 in green and blue and opaque alpha.

Add these rows to the test class table, after the `UploadRingSampleTests` row.

| Test class | Proves |
|---|---|
| `R16FloatTests` | An `R16Float` render target cleared to a random value reads back that value in red within 1e-3. An `R16Float` texture filled with random half values through `GpuProbe.WriteTexture` and read by `CopyTexture.hlsl` through its bindless shader resource view returns each value in red, with 0 in green and blue and 1 in alpha, within 1e-3. |
| `TransmittanceBlendTests` | A full-screen `FillColor.hlsl` draw of a random color c with random alpha a under `BlendMode.Transmittance`, over an `Rgba16Float` target cleared to a random color d, reads back c + d * a in every channel within 2e-3. |

Add this sentence after the paragraph that starts "`DepthQuad.hlsl` draws a full-screen triangle".

> `R16FloatTests` and `TransmittanceBlendTests` reuse `CopyTexture.hlsl` and `FillColor.hlsl`, because a `float4` load and a constant color already exercise the format and the blend state.

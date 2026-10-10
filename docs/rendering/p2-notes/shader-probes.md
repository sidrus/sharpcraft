# Shader probes

The P2 shader probes live in `tests/SharpCraft.Engine.Rendering.Tests/RhiGpu` and run on both backends in the `rendering-gpu` collection. They port the legacy OpenGL shader tests in `tests/SharpCraft.Engine.Rendering.Tests/Gpu` to the HLSL shaders with the same class names, assertions, and expected values, and add the convention probes the P2 phase lists. The OpenGL tests stay until P4.

## Probe shaders

Probe sources live in `tests/SharpCraft.Rendering.TestSupport/Shaders` and include the rendering headers exactly as the passes do. Each probe's pass constants have a mirror in the `RhiGpu` folder.

| Probe | Entries | Mirror | Contents |
|---|---|---|---|
| `Triangle.hlsl` | `VSMain`, `PSMain` | `TriangleConstants(Color, A, B, C)` | Draws one triangle whose three vertices are NDC positions in the pass constants, in the pass color. |
| `ScreenMapping.hlsl` | `CSMain` | `ScreenMappingConstants(Uv, OutputIndex)` | Stores `float4(NdcToScreenUv(ScreenUvToNdc(Uv)), ScreenUvToNdc(Uv))` from `Common/Screen.hlsli`. |
| `MatrixOrder.hlsl` | `CSMain` | `MatrixOrderConstants(Vector, OutputIndex)` | Binds `FrameConstants` at `b1` and stores `mul(float4(Vector, 1), ViewProjection)`. |
| `SkyRadiance.hlsl` | `CSRadiance`, `CSIlluminance` | `SkyProbeConstants(SunDirection, OutputIndex, SunIlluminance, MieG, ViewDirection)` | `CSRadiance` stores `SkyRadiance` from `Common/Atmosphere.hlsli` along `ViewDirection` with 16 view samples. `CSIlluminance` integrates `SkyRadiance` with 8 view samples over 4096 cosine-weighted Hammersley directions of the upper hemisphere and stores `PI` times the mean, the sky's horizontal illuminance. `SunDirection` points toward the sun. |
| `SunDisk.hlsl` | `VSDiskCenter` | `SunConstants` from `SharpCraft.Engine.Rendering.Gpu` | Includes `Passes/Sun.hlsl` and emits a full-screen triangle with `SunVaryings`, so the built `sun_ps` links against the same struct. `TexCoord` is 0.5 at the center of the target and `WorldDir` points straight up. |

`Hammersley` in `SkyRadiance.hlsl` computes the radical inverse with `reversebits`, which gives the same bits as the legacy GLSL's shift-and-mask sequence. It stays in the probe because no pass uses it until IBL arrives in P3.

## Support types

| Type | Role |
|---|---|
| `StorageReadback(device)` | `Read(record)` creates a 16-byte raw storage buffer, lets the caller record the dispatch with the buffer's heap index, copies the buffer to a readback buffer, waits idle, and returns the `float4` stored at byte 0. |
| `ProbeRenderTarget(probe, ProbeTargetSize)` | A render target of the given size and format. `Draw(pipeline, constants)` clears it to `ClearColor`, draws vertices 0 to 2 in one frame, and reads every texel back in row-major order. |
| `SkyProbe(device)` | Runs `CSRadiance` and `CSIlluminance` for a `SkySun(ToSun, Illuminance)` with a Mie asymmetry of 0.8. `SkySun.AtElevation` puts the sun in the XY plane. |
| `BackendTheoryData.CrossWith(values)` | Theory rows for every backend and value, for ported theories that already had a data column. |

The built pass shaders load through `ShaderLibrary` over the test output's `Shaders` directory. Compute probes store to a `RWByteAddressBuffer` rather than a storage texture, because one `float4` needs no texture and the matrix-order probe asks for a storage buffer.

## Tests

Every test ends by asserting `Diagnostics.ValidationErrorCount` is 0.

| Test class | Proves | Tolerance |
|---|---|---|
| `MatrixOrderTests` | A Faker matrix with entries in [-1, 1], uploaded as `FrameConstants.ViewProjection` through a 256-byte-aligned upload allocation and `SetConstantBuffer`, transforms a Faker vector in [-1, 1] as `Vector4.Transform` does. | 1e-4 per component |
| `ScreenOrientationTests` | A triangle over (-1, 0), (3, 0), (-1, 2) with `CullMode.None` fills exactly the top half of an `Rgba8Unorm` target of Faker width and even Faker height with the Faker color, from row 0, and leaves the bottom half at the Faker clear color. `NdcToScreenUv(ScreenUvToNdc(uv))` returns a Faker uv, and `ScreenUvToNdc(0, 0)` is (-1, 1). | 1/255 for colors, 1e-6 for the mapping |
| `WindingTests` | With `CullMode.Back`, the full-screen triangle (-1, -1), (-1, 3), (3, -1), which is clockwise on screen, covers every texel in its Faker color, and the same vertices in counterclockwise order leave every texel at the clear color. | 1/255 |
| `SkyIlluminanceTests` | The six legacy cases through `SkyProbe`. At the zenith the direct beam outshines the sky's illuminance 3 to 11 times and the sky matches `DaylightModel.DiffuseHorizontalIlluminance` within a factor of 2. At the horizon the sky outshines the direct beam. The sky's illuminance falls from 60 to 10 degrees. Looking at the sun, the pre-exposed sky radiance stays within half precision at 0.5, 5, 20, 45, and 90 degrees and is dimmer than the pre-exposed solar disk at 5, 20, 45, and 90 degrees. | The legacy ranges |
| `TwilightSkyTests` | The zenith radiance stays blue dominant at 0, -3, and -6 degrees, and its luminance never rises as the sun sets from 10 to -12 degrees. | Strict ordering, as the legacy test |
| `SunDiskTests` | The built `sun_ps`, sampled at the disk center into a 1x1 `Rgba32Float` target with `Color` (1, 1, 1), `Elevation` 1, and `ElevationFade` 1, renders the zenith disk at 1.469467e9 nits once the pre-exposure is divided out, keeps the pre-exposed zenith disk in [1, 65504], and is dimmer at 5 degrees than at 60 degrees. | 5% for the absolute luminance |
| `OutputTransformTests` | The built `fullscreen_vs` and `output_ps` resolve a 4x4 `Rgba32Float` scene filled with the test value into a 4x4 `Rgba8Unorm` target. Infinity, NaN, 100, 33000, and 65504 at an exposure of 1 render white, and negative infinity, -1000, and -0.5 render black. Middle gray metered by `PhysicalCamera.ExposureFromAverageLuminance` renders strictly between black and white. Every color channel of every texel is checked. | 2/255 from white or black |

**Dither allowance.** `output_ps` adds a TPDF dither of at most 1.5/255, and the `Rgba8Unorm` write rounds to the nearest of 255 steps, so a clipped channel lands at most 2/255 from 0 or 1. White means at least 1 - 2/255 and black at most 2/255, which tightens the legacy 0.99 and 0.01 thresholds to what the dither allows.

**Middle gray.** The legacy middle-gray case asserted a range of [0, 1], which every `Rgba8Unorm` texel satisfies. The port asserts the range between the black and white bounds instead, so the case fails when the metered middle gray clips to either end.

**Not ported.** The legacy bloom case waits for the bloom port in P4. `SunPassTests`, which the P2 phase also names, is not part of this set.

**Results.** `Common/Atmosphere.hlsli`, `Common/Screen.hlsli`, `sun_ps`, `fullscreen_vs`, and `output_ps` pass every probe on hardware devices, WARP, and lavapipe with no shader change, and the RHI's row-major matrices, top-left screen origin, and clockwise front faces hold on both backends.

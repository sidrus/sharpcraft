# Fragment: histogram auto-exposure

Changes to merge into `docs/rendering/rendering-architecture.md`.

## New rows for the top Decisions table

Append after the "Static meshes" row.

| Topic | Decision | Reason |
|---|---|---|
| Adapted exposure | The adapted gain lives only in a persistent GPU buffer that the auto-exposure passes write and the output pass reads through `LoadExposure`. The CPU never reads it. | The gain depends on the previous frame's gain, so keeping it on the GPU needs no readback, no stall, and no frame of latency. |

## Projects

In the `SharpCraft.Engine.Rendering` row, replace

> the light clusters and photometry (`Lighting/`), the IBL bake (`IBL/`),

with

> the light clusters and photometry (`Lighting/`), the histogram auto-exposure (`Exposure/`), the IBL bake (`IBL/`),

In the `tests/SharpCraft.Engine.Rendering.Tests` bullet, replace

> lighting and cluster (`Lighting/`), and IBL (`IBL/`) tests,

with

> lighting and cluster (`Lighting/`), exposure (`Exposure/`), and IBL (`IBL/`) tests,

## Shader toolchain, Source layout

Add these rows to the manifest table, after the `copy_ps` row.

| Name | Source | Entry | Stage |
|---|---|---|---|
| `exposure_histogram_cs` | `Passes/ExposureHistogram.hlsl` | `CSMain` | Compute |
| `exposure_average_cs` | `Passes/ExposureAverage.hlsl` | `CSMain` | Compute |

Replace

> `output_ps`, `copy_ps`, `imgui_*`, and the IBL compute shaders read only their pass constants.

with

> `output_ps`, `copy_ps`, `imgui_*`, the IBL compute shaders, and the auto-exposure compute shaders read only their pass constants.

Add this row to the header table, after the `Common/Ibl.hlsli` row.

| Header | Contents |
|---|---|
| `Common/Exposure.hlsli` | `LoadExposure(exposureIndex)`, which returns the adapted gain at byte 0 of the `ByteAddressBuffer` at `exposureIndex`, described in Auto-exposure. |

## Shader toolchain, Shared structs

Add these structs after `CopyConstants`.

> `ExposureHistogramConstants`, 24 bytes, pass constants of `exposure_histogram_cs`.
>
> | Offset | Member | Type |
> |---|---|---|
> | 0 | `SceneIndex` | `uint` |
> | 4 | `HistogramIndex` | `uint` |
> | 8 | `MinLogLuminance` | `float` |
> | 12 | `InverseLogLuminanceRange` | `float` |
> | 16 | `Width` | `uint` |
> | 20 | `Height` | `uint` |
>
> `ExposureAverageConstants`, 32 bytes, pass constants of `exposure_average_cs`.
>
> | Offset | Member | Type |
> |---|---|---|
> | 0 | `HistogramIndex` | `uint` |
> | 4 | `ExposureIndex` | `uint` |
> | 8 | `MinLogLuminance` | `float` |
> | 12 | `LogLuminanceRange` | `float` |
> | 16 | `TimeCoefficient` | `float` |
> | 20 | `InversePreExposure` | `float` |
> | 24 | `MinEv100` | `float` |
> | 28 | `MaxEv100` | `float` |

## Shader toolchain, Passes

Add this bullet after the `water_vs` and `water_ps` bullet.

> - `exposure_histogram_cs` and `exposure_average_cs` meter the scene and adapt the exposure, as Auto-exposure describes.

## Auto-exposure

Add this section after the Temporal antialiasing section.

> ## Auto-exposure
>
> `HistogramExposure` in `SharpCraft.Engine.Rendering.Exposure` ports the legacy `AutoExposure`, which is histogram-based eye adaptation. Each frame one compute pass bins the center-weighted log luminance of the pre-exposed HDR scene into 256 bins, and a second reduces the histogram to a log average, picks the gain that displays that average at middle gray within the EV100 clamp, adapts exponentially toward it from the stored gain, and clears the histogram for the next frame. The gain multiplies the pre-exposed scene in the output pass.
>
> The top Decisions table holds where the adapted gain lives.
>
> | Decision | Reason |
> |---|---|
> | The histogram window is log2 luminance -8 to 4 of the pre-exposed scene, held once in `HistogramExposure.MinLogLuminance` and `MaxLogLuminance`, and the legacy `AutoExposure` takes its constants from there. | `AutoExposureWindowTests` check that window against the daylight model, so one source keeps the two renderers metering the same range until the legacy one is deleted. |
> | Both shaders take their inputs as pass constants, 24 and 32 bytes. | Both fit in the 64-byte push-constant block, so neither pass needs an upload allocation or the `b1` slot. |
> | The exposure buffer is 4 bytes, one float. | Raw views count 4-byte elements on both backends, so one float needs no padding. |
> | The first `AddPasses` call adds an "Exposure reset" pass that copies 256 zeros and the seed gain 1.0 from one upload allocation into the two buffers. Later calls add no reset. | A new device-local buffer holds undefined contents on both backends. The average pass clears the histogram after reading it, so it stays zeroed from then on, and the seed matches the legacy `SetFloat(1.0f)`. |
> | The histogram import starts and ends in `BufferAccess(ComputeShading, UnorderedAccess)`, and the exposure import in `BufferAccess(PixelShading, ShaderResource)`. | Only the two compute passes touch the histogram, and the output pass reads the gain at pixel shading. The graph then emits one barrier into each write and one back out of the exposure buffer, as `LightClusters` does for its lists. |
> | The histogram pass reads the scene color through the graph's whole-texture view, resolved with `ResolveBindless` in the execute lambda. | The scene color is a graph transient, so its view exists only once the executor has filled the frame's resource table. |
>
> ### Types
>
> | Type | Contents |
> |---|---|
> | `ExposureAdaptation.CalculateTimeCoefficient(deltaSeconds, adaptationRate)` | `1 - exp(-clamp(deltaSeconds, 0, 0.25) * adaptationRate)`, the fraction of the way the gain moves toward its target in one frame. The 0.25-second clamp is the legacy adaptation clock's, so a hitch does not snap the exposure. |
> | `ExposureFrame(SceneColor, Width, Height, MinEv100, MaxEv100, InversePreExposure, TimeCoefficient)` | One frame's inputs. `SceneColor` is the graph reference of the pre-exposed scene color. |
> | `ExposureViews(Buffer, View)` | The exposure buffer's graph reference and its raw SRV. A later pass declares `ReadBuffer(Buffer, PixelShading)` and passes `View` to `LoadExposure`. |
>
> `HistogramExposure(IGpuDevice, PipelineLibrary)` creates two persistent `DeviceLocal` buffers with `ShaderResource`, `UnorderedAccess`, `CopyDest`, and `CopySource` usage, each with a raw SRV and a raw UAV: "Exposure histogram", 256 `uint` bins, and "Exposure", one `float`. `Dispose` releases both buffers and all four views through the device.
>
> `AddPasses(graph, frame)` runs between `BeginFrame` and `EndFrame`.
>
> 1. It imports both buffers with the states in the decisions above.
> 2. On its first call it adds "Exposure reset", which declares `CopyDest` on both buffers and copies from an upload allocation of 1,028 bytes aligned to 16.
> 3. It adds "Exposure histogram", which declares `ReadTexture` on the scene color at `ComputeShading` and `WriteBuffer` on the histogram, sets the `exposure_histogram_cs` pipeline, pushes `ExposureHistogramConstants`, and dispatches `ceil(Width / 16)` by `ceil(Height / 16)` groups.
> 4. It adds "Exposure average", which declares `WriteBuffer` on both buffers, sets the `exposure_average_cs` pipeline, pushes `ExposureAverageConstants` with the window, the frame's EV100 range, inverse pre-exposure, and time coefficient, and dispatches one group.
>
> It returns the `ExposureViews` of the exposure buffer. Every pass writes an imported buffer, so none is culled.
>
> ### Shaders
>
> `Passes/ExposureHistogram.hlsl` runs `[numthreads(16, 16, 1)]`, one thread per texel. Each group clears 256 `groupshared` bins, and each thread inside the scene loads its texel from the `Texture2D<float4>` at `SceneIndex` and takes the Rec. 709 luminance. A luminance below 0.005 goes to bin 0, which is reserved for near-black texels. Any other luminance maps to `uint(saturate((log2(luminance) - MinLogLuminance) * InverseLogLuminanceRange) * 254 + 1)`, which is bins 1 to 255. The texel's weight is `lerp(1, 0.35, smoothstep(0.15, 0.75, distance))`, where `distance` is the length from the screen center to the texel center in uv, and it adds `uint(weight * 16 + 0.5)` to its bin with `InterlockedAdd`, which is fixed point with the factor 16 canceling in the average. After a group barrier each thread adds one bin to the histogram's `RWByteAddressBuffer` with `InterlockedAdd`.
>
> `Passes/ExposureAverage.hlsl` runs `[numthreads(256, 1, 1)]`, one thread per bin. Each thread loads its bin as a float weight, 0 for bin 0, stores 0 into the bin, and writes the weight and the weight times the bin index into two `groupshared` arrays, which a tree reduction sums. Thread 0 then computes these values.
>
> - The log average `sum(weight * index) / max(sum(weight), 1) - 1`, mapped back to the luminance `exp2(logAverage / 254 * LogLuminanceRange + MinLogLuminance)`.
> - `EV100 = clamp(log2(max(luminance * InversePreExposure, 1e-9) * 100 / 12.5), MinEv100, MaxEv100)`, the reflected-light meter reading of the absolute luminance.
> - The target gain `(0.65 * 100) / (78 * 2^EV100) * InversePreExposure`, which is `PhysicalCamera.ExposureFromEv100` with the pre-exposure divided out.
> - The new gain `exp2(lerp(log2(previous), log2(target), TimeCoefficient))`, where `previous` is the stored gain, or the target when the stored gain is at most 0.
>
> It stores the new gain at byte 0 of the exposure buffer's `RWByteAddressBuffer`.
>
> `Common/Exposure.hlsli` holds `LoadExposure(exposureIndex)`, which loads the gain from the `ByteAddressBuffer` at `exposureIndex` with `asfloat`.
>
> The shaders port `histogram_build.comp` and `histogram_average.comp` one to one, except for these deviations.
>
> | Deviation | Reason |
> |---|---|
> | The center weight measures the distance from a top-left uv instead of GL's bottom-left uv. | The distance from the center is symmetric under a vertical flip, so every texel gets the same weight. |
> | The histogram pass loads the texel with `Texture2D.Load` from the bindless heap instead of `texelFetch` from a bound sampler. | It is the RHI's bindless texture access, and both read one texel at mip 0 with no filtering. |
> | The histogram and exposure buffers are raw `RWByteAddressBuffer` views with explicit byte offsets instead of `std430` storage blocks. | Buffers in the heap are `ByteAddressBuffer` or `StructuredBuffer`, as Binding model describes, and a raw view of 256 `uint`s or one `float` needs no structure. |
> | The average pass has no `pixelCount` constant. | The legacy shader declares it and never reads it. |
>
> ### Tests
>
> `ExposureAdaptationTests` in `tests/SharpCraft.Engine.Rendering.Tests/Exposure` check that a zero delta gives 0, that a Faker delta above 0.25 gives the same coefficient as 0.25, and that a Faker delta inside the clamp gives `1 - exp(-delta * rate)` within 1e-6. `AutoExposureWindowTests` in the same folder check that the darkest and brightest natural surfaces fall inside the histogram window at every sun elevation, with at least four stops of headroom on each side of middle gray.
>
> `AutoExposureConvergenceTests` in `RhiGpu` run on both backends. `ExposureMeter.Adapt(scene, timeCoefficient)` fills an imported 64 by 64 `Rgba32Float` scene color through `GpuProbe.WriteTexture`, with the `ExposureScene`'s top-half luminance in rows 0 to 31 and its bottom-half luminance below. It runs one frame of the reset, histogram, and average passes from a new `HistogramExposure` with `PhysicalCamera.MinEv100` and `MaxEv100`, then an `ExposureLoad.hlsl` pass that stores `LoadExposure` of the buffer's SRV, and copies both the exposure buffer and the loaded value to a `Readback` buffer as `LightClustersTests` does.
>
> | Case | Proves | Tolerance |
> |---|---|---|
> | Uniform scenes | A middle-gray surface under 100, 1,000, 10,000, and 100,000 lux, pre-exposed by `PhysicalCamera.ExposureFromAverageLuminance`, displays at 0.1041667 with a time coefficient of 1. | 6% |
> | Pre-exposure error | The same at 50,000 lux with the pre-exposure 8 times and 1/8 of the metered one. | 6% |
> | Mixed frame | A frame split between the 50,000 lux frame value divided by 8 and times 8 displays that frame value at middle gray. | 6% |
> | Ceiling | A scene of 1e4 at a pre-exposure of 1e-5 stores `ExposureFromEv100(MaxEv100) / preExposure`. | 1e-6 |
> | Floor | A scene of 0.1 at a pre-exposure of 100 stores `ExposureFromEv100(MinEv100) / preExposure`. | 1e-3 |
> | Half step | A Faker uniform scene, pre-exposed 1 to 3 Faker stops away from its metered exposure, adapted with a time coefficient of 0.5 from the seed gain of 1, stores a gain whose log2 is half the log2 of the gain the same scene stores with a coefficient of 1. | 1e-3 in log2 |
> | `LoadExposure` | `LoadExposure` returns exactly the stored gain. | exact |
>
> The 6% tolerance absorbs the histogram's quantization. Each bin spans 12 / 254 stops, so a uniform scene's log average lies within half a bin, about 1.7%, of its true value, and the split frame's two halves each round by up to that much. `ExposureLoad.hlsl` has the pass constants `ExposureLoadConstants(ExposureIndex, OutputIndex)`.

## GPU testing, Renderer GPU tests

Add this row to the probe table, after the `CubeConvention.hlsl` row.

| Probe | Entries | Mirror | Contents |
|---|---|---|---|
| `ExposureLoad.hlsl` | `CSMain` | `ExposureLoadConstants` | Described in the Auto-exposure section's Tests. |

Add this row to the feature test class table, after the `WaterPassTests` row.

| Test classes | Section |
|---|---|
| `AutoExposureConvergenceTests` | The Auto-exposure section's Tests |

In the list of GPU-free tests, replace

> `IblBakeScheduleTests`, `IblBakeInputsTests`,

with

> `IblBakeScheduleTests`, `IblBakeInputsTests`, `ExposureAdaptationTests`, `AutoExposureWindowTests`,

## Phases

In P4's **TDD** paragraph, replace

> Ported invariants from `TemporalAa`, `AutoExposureConvergence`, and `BloomPyramid` on both backends,

with

> Ported invariants from `TemporalAa`, `AutoExposureConvergence` (with the half-step adaptation and `LoadExposure` cases), and `BloomPyramid` on both backends, the adaptation clock and the histogram window,

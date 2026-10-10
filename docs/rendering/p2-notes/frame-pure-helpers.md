# Frame pure helpers

Three pure units that the P2 output transform, the GPU timing overlay, and Debug hot reload call.

## Manual exposure

`ManualExposure.Compute(sunElevationRadians, preExposure, compensation)` in `SharpCraft.Engine.Rendering.Lighting` returns the multiplier the output pass applies to pre-exposed scene radiance. It meters a middle-gray Lambertian surface under `DaylightModel.HorizontalIlluminance`, converts that luminance to exposure through `PhysicalCamera.ExposureFromAverageLuminance`, scales by `compensation`, and divides out the shading-time `preExposure`. Histogram auto-exposure replaces it in P4.

Middle-gray ground therefore displays at 1/9.6 (0.104) at every sun elevation, day and night. The EV100 clamp in `PhysicalCamera` never engages through this path. The darkest metered scene is the 0.05 lx night floor, which meters at EV100 -5.45, above `MinEv100` (-6). The brightest is overhead sun at about 116,000 lx, which meters near EV100 15.7, below `MaxEv100` (17).

## Pass timings

`PassTimings.FromTimestamps(passNames, ticks, periodNanoseconds)` in `SharpCraft.Engine.Rendering.Gpu` turns resolved timestamp queries into one `PassTiming(Name, Milliseconds)` per pass. Ticks `2i` and `2i + 1` are the begin and end of pass `i`, and the period is `GpuCapabilities.TimestampPeriodNanoseconds`.

- Milliseconds is `(end - begin) * periodNanoseconds / 1e6`.
- An end tick below its begin tick reports 0 ms, because some GPUs resolve timestamps slightly out of order.
- Fewer than `2 * passNames.Count` ticks throws `ArgumentException`. Extra ticks are ignored.

## Shader dependency index

`ShaderDependencyIndex` in `SharpCraft.ShaderCompiler` records, for each manifest entry, its source file and the files DXC's include handler loaded while compiling it. The hot reloader calls `Record` after every compile and `EntriesAffectedBy` for each changed path the `FileSystemWatcher` reports.

- `Record` replaces everything previously recorded for the entry, so an include removed from the source stops triggering recompiles.
- `EntriesAffectedBy` returns every entry whose source or includes contain the path, sorted ordinally, and an empty list for an unrelated path.
- Paths are normalized with `Path.GetFullPath` and compared with `OrdinalIgnoreCase` on every platform, so relative segments and case differences still match. On Linux two shader files whose names differ only in case would trigger each other's recompiles, which costs a redundant compile and nothing else.

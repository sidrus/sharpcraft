# Per-pass GPU timings

These notes cover the per-pass timestamps in `RenderGraphExecutor`, `PendingPassNames`, and `GpuTimingsHud`. They fold into the Execute and Diagnostics sections of `rendering-architecture.md`.

## Executor

`RenderGraphExecutor` times the first `TimestampQueries.Capacity / 2` surviving passes of each `Execute`, which is 128 passes. Pass `i` writes `WriteTimestamp(2i)` right after its `BeginEvent` and `WriteTimestamp(2i + 1)` right before its `EndEvent`, so the pair encloses the pass's `BeginRendering`, execute lambda, and `EndRendering`, and excludes its barrier batch. Passes past the limit run untimed.

Each `Execute` records the timed pass names under `commands.FrameNumber` in a `PendingPassNames`. At the start of the next `Execute`, after the mip check, it reads `IGpuDevice.CompletedTimestamps`. When names exist for that `FrameNumber`, it sets `LastTimings` through `PassTimings.FromTimestamps` with `GpuCapabilities.TimestampPeriodNanoseconds`. Otherwise `LastTimings` keeps its previous value. `LastTimings` is empty until a frame that ran `Execute` has completed, and it lags the current frame by two device frames.

Pairing names with ticks by frame number keeps a device frame without an `Execute`, such as an atlas upload frame, from shifting the pairing. The completed timestamps of that frame find no names, and the next completed frame finds its own. The skipped fence value that `WaitIdle` causes on Direct3D 12 has the same effect.

One `Execute` runs per device frame. A second `Execute` in the same frame would write the same timestamp slots again, which `WriteTimestamp` forbids.

## PendingPassNames

`PendingPassNames` is pure. `Record(frameNumber, names)` appends a frame's names, and frames arrive in ascending frame number order. `Take(frameNumber)` returns the names recorded for that frame, or null when none were, and forgets that frame and every older one. Names of frames older than a completed one can never complete later, so forgetting them bounds the queue at the frames in flight.

## GPU timings HUD

`GpuTimingsHud` in `SharpCraft.Client.UI` is an `IHud` named "GPU Timings". It takes a `Func<IReadOnlyList<PassTiming>>`, which the renderer binds to `RenderGraphExecutor.LastTimings`. Each draw shows one row per pass with its name and milliseconds to two decimals, then a separator and the total of all rows. It draws through `IGui` only, in a window first placed below the diagnostics HUD.

## Testing

`PendingPassNamesTests` cover returning a frame's names, null for a frame with no names, forgetting the taken frame and older ones while keeping newer ones, and taking a frame past an older one that was never taken.

| `ExecutorTimingTests` test | Proves |
|---|---|
| `LastTimings_WhenTwoPassesRanForFourFrames_ShouldTimeBothPassesInOrder` | After four frames of a two-pass graph, `LastTimings` holds exactly the two pass names in order, each with milliseconds at or above 0 and below 1000. |
| `LastTimings_WhenAFrameRanNoGraph_ShouldPairTimingsWithTheFrameThatRecordedThem` | With different pass names every frame and one device frame without an `Execute`, `LastTimings` after the last frame holds the names of the frame two device frames back. |

`GpuTimingsHud` is glue and has no test.

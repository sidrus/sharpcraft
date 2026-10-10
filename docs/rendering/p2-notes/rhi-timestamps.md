# RHI GPU timestamps

GPU timestamps join the RHI in P2 for the per-pass GPU timing overlay.

## Contract

```csharp
public static class TimestampQueries { public const int Capacity = 256; }
public sealed record GpuTimestamps(ulong FrameNumber, IReadOnlyList<ulong> Ticks);
public readonly record struct QueryRange(int First, int Count);
```

- `ICommandList.FrameNumber` is the fence value that the frame's `EndFrame` signals. It increases by 1 per frame on both backends. On Direct3D 12, `WaitIdle` also signals a fence value, so the first frame after a `WaitIdle` skips one number.
- `ICommandList.WriteTimestamp(index)` writes the GPU timestamp at the bottom of the pipe into the frame's slot `index`, and throws `ArgumentOutOfRangeException` for an index outside [0, `Capacity`). A frame writes each slot at most once, because Vulkan requires a query to be reset before it is written again.
- `IGpuDevice.CompletedTimestamps` holds the ticks of the frame that the latest `BeginFrame` waited for, which is the frame two back. `BeginFrame` publishes them after its fence wait. `Ticks` always has `Capacity` entries, with 0 for every slot that frame did not write, and `FrameNumber` is that frame's number. Before any frame has completed it holds `FrameNumber` 0 and `Capacity` zeros. A tick converts to nanoseconds through `GpuCapabilities.TimestampPeriodNanoseconds`.
- Each of the two frame slots owns its own queries, so a frame's ticks stay readable until the slot records its next frame.

## Pure logic

`TimestampWrites` tracks the slots one frame wrote. `Add` validates the index and is what makes `WriteTimestamp` throw. `FindRuns` returns the written slots as ascending contiguous `QueryRange` runs, which is what each backend resolves or reads, so unwritten queries are never read back. `Collect(values, validBits)` returns `Capacity` ticks from raw values indexed by slot, masked to the low `validBits` bits, with 0 at every unwritten slot. `Clear` runs when the slot's ticks are published.

## Direct3D 12

- Each frame slot owns a `D3D12_QUERY_HEAP_TYPE_TIMESTAMP` heap of `Capacity` queries and a `Readback` buffer of `Capacity` 8-byte ticks.
- `WriteTimestamp` records `EndQuery` with `D3D12_QUERY_TYPE_TIMESTAMP`, which writes at the bottom of the pipe.
- `EndFrame` records one `ResolveQueryData` per written run into the readback buffer at the run's slot times 8, before closing the list.
- Timestamps carry all 64 bits. The period is one second divided by the direct queue's timestamp frequency.

## Vulkan

- Each frame slot owns a `VK_QUERY_TYPE_TIMESTAMP` pool of `Capacity` queries. `BeginFrame` records `vkCmdResetQueryPool` over the whole pool at the start of the slot's command buffer.
- `WriteTimestamp` records `vkCmdWriteTimestamp2` with `VK_PIPELINE_STAGE_2_BOTTOM_OF_PIPE_BIT`.
- `BeginFrame`, after the timeline wait, reads each written run with `vkGetQueryPoolResults` using `VK_QUERY_RESULT_64_BIT` and no wait flag, and masks the ticks to the queue family's `timestampValidBits`.
- The period is `VkPhysicalDeviceLimits::timestampPeriod`.

## Capabilities

The Vulkan Required row gains timestamp support: the device's graphics and compute queue family must report a nonzero `timestampValidBits`. A family that reports 0 adds `timestampValidBits` to `MissingCapabilities`. Every Direct3D 12 direct queue supports timestamps, so the Direct3D 12 row is unchanged.

## Testing

`TimestampWrites` is unit tested.

| Test class | Proves |
|---|---|
| `TimestampTests` | A frame that writes slot 0, dispatches `WriteBuffer.hlsl`, and writes slot 1 is published after two more empty frames with its `FrameNumber`, a slot 0 tick above 0, a slot 1 tick at least the slot 0 tick, a difference under one second, and 0 in slot 2. `FrameNumber` increases by exactly 1 over three consecutive frames. `WriteTimestamp(TimestampQueries.Capacity)` throws `ArgumentOutOfRangeException` carrying the index. |

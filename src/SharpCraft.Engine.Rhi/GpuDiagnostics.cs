namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Counts validation messages reported by the debug layer or validation layer.
/// </summary>
public sealed class GpuDiagnostics
{
    private int _validationErrorCount;

    /// <summary>
    /// The number of validation errors reported since the device was created.
    /// </summary>
    public int ValidationErrorCount => Volatile.Read(ref _validationErrorCount);

    /// <summary>
    /// Records one validation error. Safe to call from driver callback threads.
    /// </summary>
    public void RecordValidationError() => Interlocked.Increment(ref _validationErrorCount);
}

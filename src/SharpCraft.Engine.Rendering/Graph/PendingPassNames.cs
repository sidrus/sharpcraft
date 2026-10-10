namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Holds the timed pass names of each recorded frame until that frame's timestamps complete.
/// Frames are recorded in ascending frame number order.
/// </summary>
public sealed class PendingPassNames
{
    private readonly Queue<(ulong FrameNumber, IReadOnlyList<string> Names)> _frames = [];

    /// <summary>Remembers the names of the passes timed in frame <paramref name="frameNumber"/>.</summary>
    public void Record(ulong frameNumber, IReadOnlyList<string> names) =>
        _frames.Enqueue((frameNumber, names));

    /// <summary>
    /// Returns the names recorded for <paramref name="frameNumber"/>, or null when none were, and forgets that frame and every older one.
    /// </summary>
    public IReadOnlyList<string>? Take(ulong frameNumber)
    {
        IReadOnlyList<string>? taken = null;
        while (_frames.TryPeek(out var oldest) && oldest.FrameNumber <= frameNumber)
        {
            _frames.Dequeue();
            if (oldest.FrameNumber == frameNumber)
            {
                taken = oldest.Names;
            }
        }

        return taken;
    }
}

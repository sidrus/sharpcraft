using SharpCraft.Engine.Rhi;
using static SharpCraft.Engine.Rendering.SkyVisibility.OccupancyClipmapLayout;

namespace SharpCraft.Engine.Rendering.SkyVisibility;

/// <summary>
/// Occupancy clipmap levels staged in the upload ring, waiting to be copied into the clipmap buffer.
/// </summary>
/// <param name="Buffer">The clipmap buffer that receives the levels.</param>
/// <param name="Levels">Each staged level's index and its staged words.</param>
public sealed record OccupancyUpload(BufferHandle Buffer, IReadOnlyList<(int Level, UploadAllocation Words)> Levels)
{
    /// <summary>
    /// Records one copy per staged level from the upload ring into that level's bytes of the clipmap buffer.
    /// </summary>
    /// <param name="commands">The frame's command list.</param>
    public void Record(ICommandList commands)
    {
        foreach (var (level, words) in Levels)
        {
            commands.CopyBuffer(words.Buffer, words.Offset, Buffer, (long)level * BytesPerLevel, words.Size);
        }
    }
}

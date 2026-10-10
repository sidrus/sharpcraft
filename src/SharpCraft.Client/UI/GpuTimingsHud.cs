using System.Globalization;
using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Client.UI;

/// <summary>
/// Shows the GPU time of each render graph pass and their total.
/// </summary>
public sealed class GpuTimingsHud(Func<IReadOnlyList<PassTiming>> timings) : IHud
{
    private static readonly Vector2 _position = new(10, 620);
    private static readonly Vector2 _size = new(320, 0);

    public string Name => "GPU Timings";

    public void Draw(double deltaTime, IGui gui, IHudContext context)
    {
        gui.SetNextWindowPos(_position, GuiCond.FirstUseEver);
        gui.SetNextWindowSize(_size, GuiCond.FirstUseEver);
        var open = true;
        if (gui.Begin(Name, ref open))
        {
            DrawRows(gui, timings());
        }

        gui.End();
    }

    private static void DrawRows(IGui gui, IReadOnlyList<PassTiming> passes)
    {
        foreach (var pass in passes)
        {
            gui.Property(pass.Name, FormatMilliseconds(pass.Milliseconds));
        }

        gui.Separator();
        gui.Property("Total", FormatMilliseconds(passes.Sum(pass => pass.Milliseconds)));
    }

    private static string FormatMilliseconds(double milliseconds) =>
        milliseconds.ToString("F2", CultureInfo.InvariantCulture) + " ms";
}

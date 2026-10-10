using SharpCraft.Client.Gameplay;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using System.Numerics;

namespace SharpCraft.Client.UI;

/// <summary>
/// Draws the block palette along the bottom of the screen, highlighting the held block.
/// </summary>
public sealed class HotbarHud(Hotbar hotbar, IAtlasUvs atlas, GuiTextureId atlasTexture, IBlockRegistry blocks) : IHud
{
    private static readonly Vector4 _dimmed = new(0.4f, 0.4f, 0.4f, 1f);
    private const float SlotSize = 48f;

    public string Name => "HotbarHud";

    public void Draw(double deltaTime, IGui gui, IHudContext context)
    {
        if (hotbar.Slots.Count == 0)
        {
            return;
        }

        var viewport = gui.GetMainViewportSize();
        gui.SetNextWindowPos(new Vector2(viewport.X * 0.5f, viewport.Y - 16f), GuiCond.Always, new Vector2(0.5f, 1f));

        var open = true;
        if (gui.Begin("Hotbar", ref open, GuiWindowSettings.NoDecoration | GuiWindowSettings.AlwaysAutoResize | GuiWindowSettings.NoInputs | GuiWindowSettings.NoSavedSettings))
        {
            for (var slot = 0; slot < hotbar.Slots.Count; slot++)
            {
                if (slot > 0)
                {
                    gui.SameLine();
                }

                DrawSlot(gui, slot);
            }

            DrawSelectedName(gui);
            gui.End();
        }
    }

    private void DrawSlot(IGui gui, int slot)
    {
        var tint = slot == hotbar.SelectedIndex ? Vector4.One : _dimmed;
        var location = hotbar.Slots[slot];

        if (IconOf(location) is { } icon && atlas.TryGetUvs(icon, out var uv))
        {
            gui.DrawImage(
                atlasTexture,
                new Vector2(SlotSize, SlotSize),
                new Vector2(uv.U, uv.V),
                new Vector2(uv.U + uv.Width, uv.V + uv.Height),
                tint);
            return;
        }

        gui.Text(location.Path, tint);
    }

    private void DrawSelectedName(IGui gui)
    {
        if (hotbar.Selected is { } selected && blocks.TryGet(selected, out var definition) && definition is not null)
        {
            gui.Text(definition.Name);
        }
    }

    private ResourceLocation? IconOf(ResourceLocation location)
    {
        if (!blocks.TryGet(location, out var definition) || definition is null)
        {
            return null;
        }

        return definition.TextureSides ?? definition.TextureTop;
    }
}

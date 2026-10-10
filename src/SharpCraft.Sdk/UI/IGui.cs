using System.Numerics;

namespace SharpCraft.Sdk.UI;

/// <summary>
/// Abstraction for the GUI system to avoid exposing ImGui directly.
/// </summary>
public interface IGui
{
    void Text(string text, Vector4? color = null);
    void Property(string label, string value, Vector4? color = null);
    void Checkbox(string label, ref bool value);
    void SliderFloat(string label, ref float value, float min, float max, string format = "%.3f");
    void SliderInt(string label, ref int value, int min, int max);
    bool Button(string label, Vector2? size = null);
    void SameLine();
    void Separator();
    void Spacing();
    void Indent(float width = 20.0f);
    void Unindent(float width = 20.0f);

    bool Begin(string name, ref bool open, GuiWindowSettings settings = GuiWindowSettings.None);
    void End();

    bool BeginTabBar(string strId);
    void EndTabBar();
    bool BeginTabItem(string label);
    void EndTabItem();
    bool CollapsingHeader(string label);

    void SetWindowFontScale(float scale);
    void SetNextWindowPos(Vector2 pos, GuiCond cond = GuiCond.None, Vector2 pivot = default);
    void SetNextWindowSize(Vector2 size, GuiCond cond = GuiCond.None);

    Vector2 GetMainViewportCenter();
    Vector2 GetMainViewportSize();

    void DrawLine(Vector2 start, Vector2 end, Vector4 color, float thickness);
    void DrawImage(GuiTextureId texture, Vector2 size, Vector2? uv0 = null, Vector2? uv1 = null, Vector4? tintCol = null, Vector4? borderCol = null);

    void Panel(string title, Action content);

    bool IsItemHovered();
    void SetTooltip(string text);

    bool BeginChild(string strId, Vector2 size = default, GuiFrameOptions frameOptions = GuiFrameOptions.None, GuiWindowSettings windowSettings = GuiWindowSettings.None);
    void EndChild();
    void SetScrollHereY(float centerYRatio = 0.5f);
    void SetKeyboardFocusHere(int offset = 0);
    bool InputText(string label, ref string input, uint maxLength, GuiInputTextOptions flags = GuiInputTextOptions.None);
    bool IsKeyPressed(GuiKey key);
    void PushStyleColor(GuiCol idx, Vector4 col);
    void PopStyleColor(int count = 1);
    void TextWrapped(string text);
    Vector2 GetContentRegionAvail();
}

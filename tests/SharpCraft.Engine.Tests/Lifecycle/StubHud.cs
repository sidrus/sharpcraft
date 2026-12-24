using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.Tests.Lifecycle;

/// <summary>
/// A HUD that draws nothing, used to observe registration.
/// </summary>
internal sealed class StubHud : IHud
{
    public string Name => "ContentHud";

    public void Draw(double deltaTime, IGui gui, IHudContext context)
    {
    }
}
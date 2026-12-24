using SharpCraft.Sdk;
using SharpCraft.Sdk.Lifecycle;

namespace SharpCraft.Engine.Tests.Lifecycle;

/// <summary>
/// Answers every message it hears and reports when it is disabled, so a test can count its live subscriptions.
/// </summary>
public sealed class EchoMod(ISharpCraftSdk sdk) : IMod
{
    public const string ModId = "echomod";
    public const string InputChannel = "mod://echo/input";
    public const string OutputChannel = "mod://echo/output";
    public const string DisabledMessage = "disabled";

    public ModManifest Manifest => new(
        Id: ModId,
        Name: "Echo",
        Author: "Test",
        Version: "1.0.0",
        Dependencies: [],
        Capabilities: [],
        Entrypoints: ["echomod.dll"]);

    public string BaseDirectory { get; set; } = string.Empty;

    public void OnEnable()
    {
        sdk.Channels.GetChannel(InputChannel).Subscribe<string>(sdk.Channels.GetChannel(OutputChannel).Publish);
    }

    public void OnDisable()
    {
        sdk.Channels.GetChannel(OutputChannel).Publish(DisabledMessage);
    }
}
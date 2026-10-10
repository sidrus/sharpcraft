using SharpCraft.Client.Controllers;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.PostProcessing;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Diagnostics;
using SharpCraft.Sdk.Lifecycle;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Client.UI;

public record struct HudContext(
    LocalPlayerController? LocalPlayer,
    LightingSystem? Lighting,
    ISharpCraftSdk Sdk,
    IEnumerable<IMod> LoadedMods,
    IDiagnosticsProvider? Diagnostics
) : IHudContext
{
    public ChunkMeshManager? MeshManager
    {
        get; init;
    }

    public PostProcessingRenderer? PostProcessing
    {
        get; init;
    }

    public IAvatarProvider? Avatar
    {
        get; init;
    }

    public IPlayer? Player => LocalPlayer;
}

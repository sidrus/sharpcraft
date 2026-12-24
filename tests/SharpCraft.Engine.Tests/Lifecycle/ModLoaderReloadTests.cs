using AwesomeAssertions;
using Bogus;
using Microsoft.Extensions.Logging.Abstractions;
using SharpCraft.Engine.Lifecycle;
using SharpCraft.Engine.UI;
using SharpCraft.Engine.Universe;
using SharpCraft.TestSupport;
using System.Text.Json;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Tests.Lifecycle;

public sealed class ModLoaderReloadTests : IDisposable
{
    private readonly string _modsDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly SharpCraftSdk _sdk = SdkFactory.CreateSdk();
    private readonly ModLoader _loader;
    private readonly List<string> _echoes = [];
    private readonly Faker _faker;

    public ModLoaderReloadTests(ITestOutputHelper output)
    {
        _faker = new TestSeed(output).CreateFaker();
        _sdk.Channels.GetChannel(EchoMod.OutputChannel).Subscribe<string>(_echoes.Add);
        _loader = new ModLoader(
            NullLogger<ModLoader>.Instance,
            modId => new ModSdk(modId, _sdk, new WorldCommandQueue(_sdk.Blocks, 1), new HudRegistry()));
        WriteEchoMod();
        _loader.LoadMods(_modsDirectory);
        _loader.EnableMods();
    }

    public void Dispose()
    {
        Directory.Delete(_modsDirectory, true);
    }

    [Fact]
    public void ReloadMods_WithSubscribedMod_ShouldRunItsHandlerOncePerMessage()
    {
        var message = _faker.Lorem.Word();
        _loader.ReloadMods();
        _echoes.Clear();

        _sdk.Channels.GetChannel(EchoMod.InputChannel).Publish(message);

        _echoes.Should().Equal(message);
    }

    [Fact]
    public void ReloadMods_WithEnabledMod_ShouldDisableItFirst()
    {
        _loader.ReloadMods();

        _echoes.Should().Equal(EchoMod.DisabledMessage);
    }

    private void WriteEchoMod()
    {
        var modDirectory = Directory.CreateDirectory(Path.Combine(_modsDirectory, EchoMod.ModId)).FullName;
        var manifest = new EchoMod(_sdk).Manifest;
        File.Copy(typeof(EchoMod).Assembly.Location, Path.Combine(modDirectory, manifest.Entrypoints[0]));
        File.WriteAllText(Path.Combine(modDirectory, "mod.json"), JsonSerializer.Serialize(manifest));
    }
}
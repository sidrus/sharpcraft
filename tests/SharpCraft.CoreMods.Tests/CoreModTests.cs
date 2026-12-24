using AwesomeAssertions;

namespace SharpCraft.CoreMods.Tests;

public class CoreModTests
{
    [Fact]
    public void OnEnable_WithShippedAssets_ShouldResolveEveryBlockFaceToARegisteredMaterial()
    {
        var sdk = SdkFactory.CreateSdk();
        var mod = new CoreMod(sdk) { BaseDirectory = AppContext.BaseDirectory };

        mod.OnEnable();

        var unresolved = sdk.Blocks.All
            .SelectMany(entry => new[]
            {
                (Block: entry.Key, Face: "top", Material: entry.Value.MaterialTop ?? entry.Value.MaterialSides),
                (Block: entry.Key, Face: "bottom", Material: entry.Value.MaterialBottom ?? entry.Value.MaterialSides),
                (Block: entry.Key, Face: "sides", Material: entry.Value.MaterialSides),
            })
            .Where(face => face.Material is not { } material || !sdk.Materials.TryGet(material, out _))
            .ToList();
        unresolved.Should().BeEmpty();
    }

    [Fact]
    public void OnEnable_WithShippedAssets_ShouldRegisterMaterialsWhoseFilesExist()
    {
        var sdk = SdkFactory.CreateSdk();
        var mod = new CoreMod(sdk) { BaseDirectory = AppContext.BaseDirectory };

        mod.OnEnable();

        var missing = sdk.Materials.All
            .SelectMany(entry => new[] { entry.Value.AlbedoPath, entry.Value.NormalPath, entry.Value.SpecularPath }
                .Select(path => (Material: entry.Key, Path: path)))
            .Where(file => file.Path is null || !File.Exists(file.Path))
            .ToList();
        sdk.Materials.All.Should().NotBeEmpty();
        missing.Should().BeEmpty();
    }
}

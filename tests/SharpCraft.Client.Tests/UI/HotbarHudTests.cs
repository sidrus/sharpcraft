using Bogus;
using NSubstitute;
using SharpCraft.Client.Gameplay;
using SharpCraft.Client.UI;
using SharpCraft.Engine.Blocks;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using System.Numerics;

namespace SharpCraft.Client.Tests.UI;

public class HotbarHudTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Draw_WhenBlockHasSideAndTopMaterials_ShouldDrawTheSideIconOverTheWholeTexture()
    {
        var block = CreateLocation();
        var sides = CreateLocation();
        var top = CreateLocation();
        var sideIcon = new GuiTextureId(_faker.Random.Int(1, 1000));
        var topIcon = new GuiTextureId(sideIcon.Value + 1);
        var gui = Draw(new BlockDefinition(block, _faker.Lorem.Word(), MaterialTop: top, MaterialSides: sides), new Dictionary<ResourceLocation, GuiTextureId> { [sides] = sideIcon, [top] = topIcon });

        gui.Received(1).DrawImage(sideIcon, Arg.Any<Vector2>(), Vector2.Zero, Vector2.One, Arg.Any<Vector4?>(), Arg.Any<Vector4?>());
    }

    [Fact]
    public void Draw_WhenBlockHasOnlyATopMaterial_ShouldDrawTheTopIcon()
    {
        var block = CreateLocation();
        var top = CreateLocation();
        var topIcon = new GuiTextureId(_faker.Random.Int(1, 1000));
        var gui = Draw(new BlockDefinition(block, _faker.Lorem.Word(), MaterialTop: top), new Dictionary<ResourceLocation, GuiTextureId> { [top] = topIcon });

        gui.Received(1).DrawImage(topIcon, Arg.Any<Vector2>(), Vector2.Zero, Vector2.One, Arg.Any<Vector4?>(), Arg.Any<Vector4?>());
    }

    private static IGui Draw(BlockDefinition definition, IReadOnlyDictionary<ResourceLocation, GuiTextureId> icons)
    {
        var blocks = new BlockRegistry();
        blocks.Register(definition.Id, definition);
        var gui = Substitute.For<IGui>();
        gui.Begin(Arg.Any<string>(), ref Arg.Any<bool>(), Arg.Any<GuiWindowSettings>()).Returns(true);

        new HotbarHud(new Hotbar([definition.Id]), icons, blocks).Draw(0.0, gui, Substitute.For<IHudContext>());

        return gui;
    }

    private ResourceLocation CreateLocation() => new(_faker.Random.AlphaNumeric(8), _faker.Random.AlphaNumeric(8));
}

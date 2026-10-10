using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi.D3D12;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.Tests;

public sealed class D3D12RequirementsTests
{
    private static readonly FeatureLevel[] _qualifyingFeatureLevels = [FeatureLevel.Level_12_0, FeatureLevel.Level_12_1, FeatureLevel.Level_12_2];
    private static readonly ShaderModel[] _qualifyingShaderModels = [ShaderModel.Model6_6, ShaderModel.Model6_7, ShaderModel.Model6_8];

    private readonly Faker _faker = new();

    [Fact]
    public void FindMissing_WhenDeviceMeetsEveryRequirement_ShouldReturnNothing()
    {
        var support = new D3D12FeatureSupport(
            _faker.PickRandom(_qualifyingFeatureLevels),
            _faker.PickRandom(_qualifyingShaderModels),
            ResourceBindingTier.Tier3,
            true);

        var missing = D3D12Requirements.FindMissing(support);

        missing.Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_WhenDeviceIsJustBelowEveryRequirement_ShouldListEveryRequirement()
    {
        var support = new D3D12FeatureSupport(FeatureLevel.Level_11_1, ShaderModel.Model6_5, ResourceBindingTier.Tier2, false);

        var missing = D3D12Requirements.FindMissing(support);

        missing.Should().BeEquivalentTo(
        [
            D3D12Requirement.FeatureLevel12_0,
            D3D12Requirement.ShaderModel6_6,
            D3D12Requirement.ResourceBindingTier3,
            D3D12Requirement.EnhancedBarriers
        ]);
    }

    [Fact]
    public void FindMissing_WhenOnlyEnhancedBarriersAreAbsentAtTheMinimumLevels_ShouldListOnlyEnhancedBarriers()
    {
        var support = new D3D12FeatureSupport(FeatureLevel.Level_12_0, ShaderModel.Model6_6, ResourceBindingTier.Tier3, false);

        var missing = D3D12Requirements.FindMissing(support);

        missing.Should().Equal(D3D12Requirement.EnhancedBarriers);
    }
}

using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// Checks a device's reported capabilities against what the backend requires.
/// </summary>
internal static class D3D12Requirements
{
    /// <summary>
    /// Lists every required capability the device lacks.
    /// </summary>
    /// <param name="support">The device's reported capabilities.</param>
    /// <returns>The missing requirements, empty when the device qualifies.</returns>
    public static IReadOnlyList<D3D12Requirement> FindMissing(D3D12FeatureSupport support)
    {
        var missing = new List<D3D12Requirement>();
        if (support.FeatureLevel < FeatureLevel.Level_12_0)
        {
            missing.Add(D3D12Requirement.FeatureLevel12_0);
        }

        if (support.ShaderModel < ShaderModel.Model6_6)
        {
            missing.Add(D3D12Requirement.ShaderModel6_6);
        }

        if (support.ResourceBindingTier < ResourceBindingTier.Tier3)
        {
            missing.Add(D3D12Requirement.ResourceBindingTier3);
        }

        if (!support.EnhancedBarriers)
        {
            missing.Add(D3D12Requirement.EnhancedBarriers);
        }

        return missing;
    }
}

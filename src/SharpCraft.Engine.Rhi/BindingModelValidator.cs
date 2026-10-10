namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Checks a reflected SPIR-V layout against the binding model both backends share.
/// </summary>
public static class BindingModelValidator
{
    /// <summary>
    /// The largest push-constant block both backends accept.
    /// </summary>
    public const int MaxPushConstantBytes = 64;

    private const string CounterPrefix = "counter.var.";

    /// <summary>
    /// Lists every way the layout breaks the binding model.
    /// </summary>
    /// <param name="layout">The reflected layout.</param>
    /// <returns>The violations, empty when the layout fits the model.</returns>
    public static IReadOnlyList<BindingViolation> Validate(ShaderBindingLayout layout)
    {
        var violations = layout.Bindings
            .Select(ToViolation)
            .OfType<BindingViolation>()
            .ToList();

        if (layout.PushConstantBytes > MaxPushConstantBytes)
        {
            violations.Add(new BindingViolation(BindingViolationKind.OversizedPushConstants, layout.PushConstantName));
        }

        return violations;
    }

    private static BindingViolation? ToViolation(ReflectedBinding binding) => binding switch
    {
        _ when binding.Name.StartsWith(CounterPrefix, StringComparison.Ordinal) => new BindingViolation(BindingViolationKind.CounterBinding, binding.Name),
        (0, 0, DescriptorKind.SampledImage or DescriptorKind.StorageImage or DescriptorKind.StorageBuffer, _) => null,
        (0, 1, DescriptorKind.Sampler, _) => null,
        (1, 0, DescriptorKind.UniformBuffer, _) => null,
        _ => new BindingViolation(BindingViolationKind.StrayBinding, binding.Name)
    };
}

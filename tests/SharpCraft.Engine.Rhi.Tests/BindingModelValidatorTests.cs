using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Engine.Rhi.Tests;

public class BindingModelValidatorTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Validate_WhenEveryBindingIsInTheModel_ShouldReturnNoViolations()
    {
        ReflectedBinding[] bindings =
        [
            new(0, 0, DescriptorKind.SampledImage, _faker.Hacker.Noun()),
            new(0, 0, DescriptorKind.StorageImage, _faker.Hacker.Noun()),
            new(0, 0, DescriptorKind.StorageBuffer, _faker.Hacker.Noun()),
            new(0, 1, DescriptorKind.Sampler, _faker.Hacker.Noun()),
            new(1, 0, DescriptorKind.UniformBuffer, _faker.Hacker.Noun())
        ];

        var violations = BindingModelValidator.Validate(new ShaderBindingLayout(bindings, 64, _faker.Hacker.Noun()));

        violations.Should().BeEmpty();
    }

    [Fact]
    public void Validate_WhenACounterBindingIsPresent_ShouldReportACounterBinding()
    {
        var counter = new ReflectedBinding(
            _faker.Random.UInt(0, 8),
            _faker.Random.UInt(0, 8),
            DescriptorKind.StorageBuffer,
            $"counter.var.{_faker.Hacker.Noun()}");

        var violations = BindingModelValidator.Validate(new ShaderBindingLayout([counter], 0, string.Empty));

        violations.Should().Equal(new BindingViolation(BindingViolationKind.CounterBinding, counter.Name));
    }

    [Fact]
    public void Validate_WhenPushConstantsExceed64Bytes_ShouldReportOversizedPushConstants()
    {
        var blockName = _faker.Hacker.Noun();
        var size = _faker.Random.Int(65, 256);

        var violations = BindingModelValidator.Validate(new ShaderBindingLayout([], size, blockName));

        violations.Should().Equal(new BindingViolation(BindingViolationKind.OversizedPushConstants, blockName));
    }

    [Fact]
    public void Validate_WhenABindingIsOutsideTheModel_ShouldReportAStrayBinding()
    {
        var stray = new ReflectedBinding(
            _faker.Random.UInt(2, 8),
            _faker.Random.UInt(0, 8),
            _faker.PickRandom<DescriptorKind>(),
            _faker.Hacker.Noun());

        var violations = BindingModelValidator.Validate(new ShaderBindingLayout([stray], 0, string.Empty));

        violations.Should().Equal(new BindingViolation(BindingViolationKind.StrayBinding, stray.Name));
    }
}

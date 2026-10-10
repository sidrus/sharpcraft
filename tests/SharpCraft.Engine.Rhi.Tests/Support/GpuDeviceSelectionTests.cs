using AwesomeAssertions;
using Bogus;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Support;

public class GpuDeviceSelectionTests
{
    private readonly Faker _faker = new();
    private readonly GpuDeviceSelection _selection = new(NullLogger<GpuDeviceSelection>.Instance);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ParseAdapter_WhenTheVariableIsUnset_ShouldReturnHardware(string? value)
    {
        var adapter = GpuDeviceSelection.ParseAdapter(value);

        adapter.Should().Be(GpuAdapterKind.Hardware);
    }

    [Theory]
    [InlineData("hardware", GpuAdapterKind.Hardware)]
    [InlineData("Hardware", GpuAdapterKind.Hardware)]
    [InlineData("software", GpuAdapterKind.Software)]
    [InlineData("SOFTWARE", GpuAdapterKind.Software)]
    public void ParseAdapter_WhenTheValueNamesAnAdapter_ShouldReturnThatAdapterIgnoringCase(string value, GpuAdapterKind expected)
    {
        var adapter = GpuDeviceSelection.ParseAdapter(value);

        adapter.Should().Be(expected);
    }

    [Fact]
    public void ParseAdapter_WhenTheValueIsUnknown_ShouldThrowArgumentException()
    {
        var value = _faker.Random.AlphaNumeric(12);

        var parse = () => GpuDeviceSelection.ParseAdapter(value);

        parse.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WhenHardwareHasNoAdapter_ShouldReturnTheSoftwareDevice()
    {
        var software = Substitute.For<IGpuDevice>();

        var device = _selection.Create(
            GpuAdapterKind.Hardware,
            adapter => adapter == GpuAdapterKind.Software ? software : throw new GpuDeviceUnavailableException(GpuDeviceUnavailableReason.NoAdapter, []));

        device.Should().BeSameAs(software);
    }

    [Fact]
    public void Create_WhenHardwareLacksCapabilities_ShouldThrowWithoutFallingBack()
    {
        var missing = _faker.Lorem.Words().ToList();
        var requested = new List<GpuAdapterKind>();

        var create = () => _selection.Create(
            GpuAdapterKind.Hardware,
            adapter =>
            {
                requested.Add(adapter);
                throw new GpuDeviceUnavailableException(GpuDeviceUnavailableReason.MissingCapabilities, missing);
            });

        create.Should().Throw<GpuDeviceUnavailableException>().Which.MissingCapabilities.Should().Equal(missing);
        requested.Should().Equal(GpuAdapterKind.Hardware);
    }

    [Fact]
    public void Create_WhenSoftwareHasNoAdapter_ShouldThrowNoAdapter()
    {
        var requested = new List<GpuAdapterKind>();

        var create = () => _selection.Create(
            GpuAdapterKind.Software,
            adapter =>
            {
                requested.Add(adapter);
                throw new GpuDeviceUnavailableException(GpuDeviceUnavailableReason.NoAdapter, []);
            });

        create.Should().Throw<GpuDeviceUnavailableException>().Which.Reason.Should().Be(GpuDeviceUnavailableReason.NoAdapter);
        requested.Should().Equal(GpuAdapterKind.Software);
    }
}

using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>The availability check.</summary>
public sealed class OpenSrsAvailabilityTests
{
    /// <summary>Asks the plugin about a name.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="name">The name.</param>
    /// <returns>The answer.</returns>
    private static Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> Ask(
        OpenSrsHarness harness,
        string name)
    {
        return harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(OpenSrsHarness.Connection(), name),
            CancellationToken.None);
    }

    /// <summary>A free name is available.</summary>
    [Fact]
    public async Task CheckAvailability_FreeName_IsAvailable()
    {
        var result = await Ask(OpenSrsHarness.WithHeldDomain(), "free.example");

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(result.Value?.IsAvailable);
    }

    /// <summary>
    /// A name the reseller holds, a name taken by another reseller and a premium name are not available.
    /// </summary>
    [Fact]
    public async Task CheckAvailability_TakenOrPremium_IsNotAvailable()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.TakenElsewhere.Add("other.example");
        harness.Server.Premium.Add("premium.example");

        Assert.False((await Ask(harness, OpenSrsHarness.Held)).Value?.IsAvailable);
        Assert.False((await Ask(harness, "other.example")).Value?.IsAvailable);
        Assert.False((await Ask(harness, "premium.example")).Value?.IsAvailable);
    }

    /// <summary>A top level domain OpenSRS does not service is refused with that reason.</summary>
    [Fact]
    public async Task CheckAvailability_UnservicedTld_IsRefused()
    {
        var result = await Ask(OpenSrsHarness.WithHeldDomain(), "name.invalid");

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
    }

    /// <summary>Text that is not a domain name is not available and asks OpenSRS nothing.</summary>
    [Fact]
    public async Task CheckAvailability_NotAName_IsNotAvailableWithoutACall()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await Ask(harness, "not a name");

        Assert.False(result.Value?.IsAvailable);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A lookup answer the plugin does not know throws instead of guessing.</summary>
    [Fact]
    public async Task CheckAvailability_UnknownCode_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = _ => FakeAnswer.Ok(FakeOpenSrsServer.Reply(300, false, null));

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(() => Ask(harness, "free.example"));

        Assert.Equal(OpenSrsApiFailure.Undecided, failure.Failure);
    }

    /// <summary>A taken name says it is registered, and a premium name says only that it is not offered.</summary>
    [Fact]
    public async Task CheckAvailability_NotAvailable_SaysWhy()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.TakenElsewhere.Add("other.example");
        harness.Server.Premium.Add("premium.example");

        var taken = await Ask(harness, "other.example");
        var premium = await Ask(harness, "premium.example");
        var free = await Ask(harness, "free.example");

        Assert.Equal(RegistrarAvailabilityReason.Registered, taken.Value?.Reason);
        Assert.Equal(RegistrarAvailabilityReason.Other, premium.Value?.Reason);
        Assert.Null(free.Value?.Reason);
    }
}

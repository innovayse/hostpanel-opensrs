using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>
/// Renewals: money is spent, so the plugin renews only when the registrar is still at the expiry the host held.
/// </summary>
public sealed class OpenSrsRenewTests
{
    /// <summary>Builds a renewal of the held domain.</summary>
    /// <param name="years">The years to add.</param>
    /// <param name="before">The expiry the host held, or <see langword="null"/>.</param>
    /// <returns>The context.</returns>
    private static RegistrarRenewContext Context(int years = 1, DateTimeOffset? before = null)
    {
        return new RegistrarRenewContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), years, before);
    }

    /// <summary>A renewal names the expiry year the registry holds and adds the years.</summary>
    [Fact]
    public async Task Renew_HeldDomain_AddsTheYears()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var before = harness.Server.Find(OpenSrsHarness.Held)!.Expires;

        var result = await harness.Plugin.RenewAsync(Context(3), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(before.AddYears(3), result.Value?.ExpiresAt);
        var request = harness.Server.Requests.Single(item => item.Action == "RENEW").Attributes;
        Assert.Equal("2027", request.Text("currentexpirationyear"));
        Assert.Equal("3", request.Text("period"));
    }

    /// <summary>A repeat of a renewal whose answer was lost does not renew again.</summary>
    [Fact]
    public async Task Renew_RepeatWithTheSameExpiry_DoesNotRenewAgain()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var before = harness.Server.Find(OpenSrsHarness.Held)!.Expires;

        await harness.Plugin.RenewAsync(Context(1, before), CancellationToken.None);
        var repeat = await harness.Plugin.RenewAsync(Context(1, before), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal(before.AddYears(1), repeat.Value?.ExpiresAt);
        Assert.Equal(1, harness.Server.Count("RENEW"));
    }

    /// <summary>A periods outside what OpenSRS renews is refused before anything is spent.</summary>
    [Fact]
    public async Task Renew_PeriodOutOfRange_IsRefused()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.RenewAsync(Context(11), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(0, harness.Server.Count("RENEW"));
    }

    /// <summary>The answer that the year is already renewed is an outcome, with the expiry read again.</summary>
    [Fact]
    public async Task Renew_AlreadyRenewedForTheYear_IsAlreadyApplied()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "RENEW"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(555, false, null)) : null;

        var result = await harness.Plugin.RenewAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(harness.Server.Find(OpenSrsHarness.Held)!.Expires, result.Value?.ExpiresAt);
    }

    /// <summary>Insufficient funds is a refusal, and an ambiguous code throws.</summary>
    [Fact]
    public async Task Renew_Refusals_AreClassifiedOrThrow()
    {
        var poor = OpenSrsHarness.WithHeldDomain();
        poor.Server.Override = request => request.Action == "RENEW"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(440, false, null)) : null;
        var odd = OpenSrsHarness.WithHeldDomain();
        odd.Server.Override = request => request.Action == "RENEW"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(465, false, null)) : null;

        var refused = await poor.Plugin.RenewAsync(Context(), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.InsufficientFunds, refused.Reason);
        await Assert.ThrowsAsync<OpenSrsApiException>(() => odd.Plugin.RenewAsync(Context(), CancellationToken.None));
    }

    /// <summary>A domain the reseller does not hold is not found and nothing is renewed.</summary>
    [Fact]
    public async Task Renew_UnknownDomain_IsNotFound()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var context = new RegistrarRenewContext(
            OpenSrsHarness.Connection(),
            OpenSrsHarness.Domain("missing.example"),
            1,
            null);

        var result = await harness.Plugin.RenewAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal(0, harness.Server.Count("RENEW"));
    }
}

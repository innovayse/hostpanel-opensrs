using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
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

    /// <summary>
    /// Without the expiry of the host the plugin cannot tell a repeat from a new renewal: it names the year it has just
    /// read, the registry has nothing to compare with, and the domain is renewed again. The README says so.
    /// </summary>
    [Fact]
    public async Task Renew_RepeatWithoutTheHostExpiry_RenewsAgain()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var before = harness.Server.Find(OpenSrsHarness.Held)!.Expires;

        await harness.Plugin.RenewAsync(Context(), CancellationToken.None);
        var repeat = await harness.Plugin.RenewAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, repeat.Outcome);
        Assert.Equal(before.AddYears(2), repeat.Value?.ExpiresAt);
        Assert.Equal(2, harness.Server.Count("RENEW"));
    }

    /// <summary>
    /// The renewal names the year of the expiry the host held, not the year the plugin read. When that year is not the
    /// year the registry holds, the answer "already renewed" says nothing about this renewal, so it is not reported as
    /// done.
    /// </summary>
    [Fact]
    public async Task Renew_HostYearDiffersFromTheRegistry_IsNotReportedAsRenewed()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var before = harness.Server.Find(OpenSrsHarness.Held)!.Expires;
        var hostExpiry = new DateTimeOffset(2028, 1, 15, 0, 0, 0, TimeSpan.Zero);

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.RenewAsync(Context(1, hostExpiry), CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Undecided, failure.Failure);
        var request = harness.Server.Requests.Single(item => item.Action == "RENEW").Attributes;
        Assert.Equal("2028", request.Text("currentexpirationyear"));
        Assert.Equal(before, harness.Server.Find(OpenSrsHarness.Held)!.Expires);
    }

    /// <summary>A period outside what OpenSRS renews is refused before anything is spent.</summary>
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
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(555, false, null))
            : null;

        var result = await harness.Plugin.RenewAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(harness.Server.Find(OpenSrsHarness.Held)!.Expires, result.Value?.ExpiresAt);
    }

    /// <summary>Insufficient funds is a refusal.</summary>
    [Fact]
    public async Task Renew_InsufficientFunds_IsRefused()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "RENEW"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(440, false, null))
            : null;

        var refused = await harness.Plugin.RenewAsync(Context(), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.InsufficientFunds, refused.Reason);
    }

    /// <summary>
    /// A code that is ambiguous for a renewal throws: 465 is not "already renewed", and 480 says the domain is not
    /// held, which the renewal had already found out.
    /// </summary>
    /// <param name="code">The response code.</param>
    [Theory]
    [InlineData(465)]
    [InlineData(480)]
    public async Task Renew_AmbiguousCode_Throws(int code)
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "RENEW"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(code, false, null))
            : null;

        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.RenewAsync(Context(), CancellationToken.None));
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

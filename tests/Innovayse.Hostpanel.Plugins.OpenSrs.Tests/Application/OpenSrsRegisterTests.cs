using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>Registering a domain: what is sent, what is refused, and what is never reported as done.</summary>
public sealed class OpenSrsRegisterTests
{
    /// <summary>Builds the registration every test sends.</summary>
    /// <param name="name">The name to register.</param>
    /// <param name="years">The period in years.</param>
    /// <returns>The context.</returns>
    private static RegistrarRegisterContext Context(string name = "new.example", int years = 1)
    {
        return new RegistrarRegisterContext(
            OpenSrsHarness.Connection(),
            name,
            years,
            true,
            false,
            ["NS1.Example.Test", "ns2.example.test"],
            OpenSrsHarness.SampleContact);
    }

    /// <summary>
    /// A registration is sent with the period, the flags, the nameservers and a generated profile, and the new domain
    /// is reported with its expiry.
    /// </summary>
    [Fact]
    public async Task Register_FreeName_RegistersAndReportsTheExpiry()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());

        var result = await harness.Plugin.RegisterAsync(Context(years: 2), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("new.example", result.Value?.RegistrarRef);
        Assert.False(result.Value?.RequiresPolling);
        Assert.NotNull(result.Value?.ExpiresAt);
        var order = harness.Server.Requests.Single(request => request.Action == "SW_REGISTER").Attributes;
        Assert.Equal("2", order.Text("period"));
        Assert.Equal("1", order.Text("f_whois_privacy"));
        Assert.Equal(OpenSrsLimits.ProfileUsernameLength, order.Text("reg_username")?.Length);
        Assert.Equal(OpenSrsLimits.ProfilePasswordLength, order.Text("reg_password")?.Length);
        Assert.Equal(new[] { "ns1.example.test", "ns2.example.test" }, harness.Server.Find("new.example")!.Nameservers);
    }

    /// <summary>Every registration gets a profile of its own, so a password is never reused.</summary>
    [Fact]
    public async Task Register_TwoNames_GetDifferentProfiles()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());

        await harness.Plugin.RegisterAsync(Context("one.example"), CancellationToken.None);
        await harness.Plugin.RegisterAsync(Context("two.example"), CancellationToken.None);

        var passwords = harness.Server.Requests
            .Where(request => request.Action == "SW_REGISTER")
            .Select(request => request.Attributes.Text("reg_password"))
            .ToList();
        Assert.Equal(2, passwords.Distinct().Count());
    }

    /// <summary>A name that is taken, or a premium name, is refused as unavailable and nothing is ordered.</summary>
    [Fact]
    public async Task Register_TakenOrPremium_IsRefusedWithoutAnOrder()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.TakenElsewhere.Add("other.example");
        harness.Server.Premium.Add("premium.example");

        var taken = await harness.Plugin.RegisterAsync(Context("other.example"), CancellationToken.None);
        var premium = await harness.Plugin.RegisterAsync(Context("premium.example"), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, taken.Reason);
        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, premium.Reason);
        Assert.Equal(0, harness.Server.Count("SW_REGISTER"));
    }

    /// <summary>A top level domain OpenSRS does not service is refused with that reason.</summary>
    [Fact]
    public async Task Register_UnservicedTld_IsRefused()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());

        var result = await harness.Plugin.RegisterAsync(Context("name.invalid"), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.TldNotSupported, result.Reason);
    }

    /// <summary>
    /// A period outside what OpenSRS sells, and a text that is no name, are refused without a call that spends money.
    /// </summary>
    [Fact]
    public async Task Register_InvalidInput_IsRefusedWithoutAnOrder()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());

        var tooLong = await harness.Plugin.RegisterAsync(Context(years: 11), CancellationToken.None);
        var tooShort = await harness.Plugin.RegisterAsync(Context(years: 0), CancellationToken.None);
        var notAName = await harness.Plugin.RegisterAsync(Context("not a name"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, tooLong.Outcome);
        Assert.Equal(PanelOperationOutcome.Refused, tooShort.Outcome);
        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, notAName.Reason);
        Assert.Equal(0, harness.Server.Count("SW_REGISTER"));
    }

    /// <summary>A refusal with a code that has a clear meaning is an outcome with that reason.</summary>
    [Fact]
    public async Task Register_InsufficientFunds_IsRefused()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.RegisterMode = FakeRegisterMode.Rejected;
        harness.Server.RejectCode = 440;

        var result = await harness.Plugin.RegisterAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.InsufficientFunds, result.Reason);
        Assert.Null(harness.Server.Find("new.example"));
    }

    /// <summary>
    /// A refusal with a code the plugin does not classify throws, so the host does not treat it as final.
    /// </summary>
    /// <param name="code">The response code.</param>
    [Theory]
    [InlineData(999)]
    [InlineData(300)]
    [InlineData(465)]
    [InlineData(400)]
    public async Task Register_UnclassifiedRefusal_Throws(int code)
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.RegisterMode = FakeRegisterMode.Rejected;
        harness.Server.RejectCode = code;

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.RegisterAsync(Context(), CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Undecided, failure.Failure);
    }

    /// <summary>
    /// An order that OpenSRS put in its pending queue instead of carrying out is never reported as done.
    /// </summary>
    [Fact]
    public async Task Register_ForcedIntoThePendingQueue_Throws()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.RegisterMode = FakeRegisterMode.ForcedPending;

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.RegisterAsync(Context(), CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Queued, failure.Failure);
    }

    /// <summary>
    /// An order that OpenSRS put in its pending queue does not take the name, so the lookup of a retry still says
    /// available. The retry finds the queued order in the list of orders and does not queue a second one.
    /// </summary>
    [Fact]
    public async Task Register_RepeatAfterForcedPending_FindsTheQueuedOrder()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.RegisterMode = FakeRegisterMode.ForcedPending;
        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.RegisterAsync(Context(), CancellationToken.None));

        var repeat = await harness.Plugin.RegisterAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.True(repeat.Value?.RequiresPolling);
        Assert.Equal(1, harness.Server.Count("SW_REGISTER"));
    }

    /// <summary>
    /// A pending order of another kind for the name, a renewal for example, is not an earlier attempt to register it.
    /// </summary>
    [Fact]
    public async Task Register_PendingOrderOfAnotherKind_StillOrders()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.Orders["new.example"] = [new FakeOrder("renew", "pending", false)];

        var result = await harness.Plugin.RegisterAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, harness.Server.Count("SW_REGISTER"));
    }

    /// <summary>
    /// An order accepted for an asynchronous registry asks to be polled, and a repeat finds that order instead of
    /// ordering again.
    /// </summary>
    [Fact]
    public async Task Register_AsynchronousRegistry_AsksToBePolledAndARepeatFindsIt()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.RegisterMode = FakeRegisterMode.Asynchronous;

        var first = await harness.Plugin.RegisterAsync(Context(), CancellationToken.None);
        var repeat = await harness.Plugin.RegisterAsync(Context(), CancellationToken.None);
        var pending = await harness.Plugin.CheckDomainActiveAsync(
            OpenSrsHarness.DomainContext("new.example"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.True(first.Value?.RequiresPolling);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, repeat.Outcome);
        Assert.Equal(first.Value?.RegistrarRef, repeat.Value?.RegistrarRef);
        Assert.Equal(1, harness.Server.Count("SW_REGISTER"));
        Assert.True(pending.Value?.RequiresPolling);
    }

    /// <summary>A registration that OpenSRS says succeeded but does not list is not reported as done.</summary>
    [Fact]
    public async Task Register_SuccessThatIsNotListed_Throws()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.Override = request => request.Action == "SW_REGISTER"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, null))
            : null;

        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.RegisterAsync(Context(), CancellationToken.None));
    }

    /// <summary>
    /// A name that is taken by a registration waiting at a registry that is not ours is refused as unavailable.
    /// </summary>
    [Fact]
    public async Task Register_SomeoneElsesWaitingRegistration_IsRefused()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.Override = request => request.Action == "LOOKUP"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(221, true, OpenSrsAssoc.Empty.With("status", "taken")))
            : null;

        var result = await harness.Plugin.RegisterAsync(Context(), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.DomainUnavailable, result.Reason);
    }
}

using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>The checks the SDK ships for a registrar plugin, run against the plugin over the fake OpenSRS.</summary>
public sealed class OpenSrsContractTests
{
    /// <summary>The domain the contract checks write to.</summary>
    private const string Held = OpenSrsHarness.Held;

    /// <summary>Registering twice buys once, and the repeat answers the same reference.</summary>
    [Fact]
    public async Task Register_CalledTwice_BuysOnce()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var context = new RegistrarRegisterContext(
            OpenSrsHarness.Connection(),
            "new.example",
            2,
            false,
            true,
            [],
            OpenSrsHarness.SampleContact);

        var first = await RegistrarContract.AssertRegisterIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal("new.example", first.Value?.RegistrarRef);
        Assert.Equal(1, harness.Server.Count("SW_REGISTER"));
    }

    /// <summary>Starting a transfer twice starts it once.</summary>
    [Fact]
    public async Task Transfer_CalledTwice_StartsOnce()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var context = new RegistrarTransferContext(
            OpenSrsHarness.Connection(),
            "moved.example",
            "SYNTH-EPP-5521",
            false,
            OpenSrsHarness.SampleContact);

        var first = await RegistrarContract.AssertTransferIsIdempotentAsync(harness.Plugin, context);

        Assert.True(first.Value?.RequiresPolling);
        Assert.Equal(1, harness.Server.Count("SW_REGISTER"));
    }

    /// <summary>Renewing twice with the expiry the host held renews once.</summary>
    [Fact]
    public async Task Renew_CalledTwiceWithTheHostExpiry_RenewsOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var before = harness.Server.Find(Held)!.Expires;
        var context = new RegistrarRenewContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), 1, before);

        var first = await RegistrarContract.AssertRenewIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(before.AddYears(1), first.Value?.ExpiresAt);
        Assert.Equal(1, harness.Server.Count("RENEW"));
    }

    /// <summary>Cancelling a transfer twice cancels once.</summary>
    [Fact]
    public async Task CancelTransfer_CalledTwice_CancelsOnce()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.TransferStatus["moved.example"] = "pending_owner";

        await RegistrarContract.AssertCancelTransferIsIdempotentAsync(
            harness.Plugin,
            OpenSrsHarness.DomainContext("moved.example"));

        Assert.Equal(1, harness.Server.Count("CANCEL_TRANSFER"));
    }

    /// <summary>Preparing an outgoing transfer twice unlocks once.</summary>
    [Fact]
    public async Task InitiateOutgoingTransfer_CalledTwice_UnlocksOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertInitiateOutgoingTransferIsIdempotentAsync(
            harness.Plugin,
            OpenSrsHarness.DomainContext());

        Assert.False(harness.Server.Find(Held)!.Locked);
    }

    /// <summary>Setting the same nameservers twice writes once.</summary>
    [Fact]
    public async Task SetNameservers_CalledTwice_WritesOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var context = new RegistrarNameserversContext(
            OpenSrsHarness.Connection(),
            OpenSrsHarness.Domain(),
            ["ns3.example.test", "ns4.example.test"]);

        await RegistrarContract.AssertSetNameserversIsIdempotentAsync(harness.Plugin, context);

        Assert.Equal(1, harness.Server.Count("ADVANCED_UPDATE_NAMESERVERS"));
        Assert.Equal(new[] { "ns3.example.test", "ns4.example.test" }, harness.Server.Find(Held)!.Nameservers);
    }

    /// <summary>Switching auto renew on twice changes it once.</summary>
    [Fact]
    public async Task SetAutoRenew_CalledTwice_ChangesOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertSetAutoRenewIsIdempotentAsync(
            harness.Plugin,
            new RegistrarFlagContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), true));

        Assert.True(harness.Server.Find(Held)!.AutoRenew);
    }

    /// <summary>Switching WHOIS privacy on twice changes it once.</summary>
    [Fact]
    public async Task SetWhoisPrivacy_CalledTwice_ChangesOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertSetWhoisPrivacyIsIdempotentAsync(
            harness.Plugin,
            new RegistrarFlagContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), true));

        Assert.Equal("enabled", harness.Server.Find(Held)!.Privacy);
    }

    /// <summary>Unlocking twice unlocks once.</summary>
    [Fact]
    public async Task SetRegistrarLock_CalledTwice_UnlocksOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertSetRegistrarLockIsIdempotentAsync(
            harness.Plugin,
            new RegistrarFlagContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), false));

        Assert.False(harness.Server.Find(Held)!.Locked);
    }

    /// <summary>Setting the same contact twice writes once.</summary>
    [Fact]
    public async Task SetContact_CalledTwice_WritesOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var contact = OpenSrsHarness.SampleContact with { City = "Another City" };

        await RegistrarContract.AssertSetContactIsIdempotentAsync(
            harness.Plugin,
            new RegistrarContactContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), contact));

        Assert.Equal(1, harness.Server.Count("MODIFY"));
    }

    /// <summary>
    /// Every read of a domain the reseller holds answers a value, or the not supported the interface allows.
    /// </summary>
    [Fact]
    public async Task Reads_OfAHeldDomain_AnswerValues()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertReadsAnswerValuesAsync(harness.Plugin, OpenSrsHarness.DomainContext());
    }

    /// <summary>
    /// Every operation on a domain the reseller does not hold answers not found, or the not supported the interface
    /// allows, and none throws.
    /// </summary>
    [Fact]
    public async Task Operations_OnAnUnknownDomain_AreNotFound()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await RegistrarContract.AssertUnknownDomainIsNotFoundAsync(
            harness.Plugin,
            OpenSrsHarness.DomainContext("missing.example"));
    }

    /// <summary>
    /// The connection test answers for a good key, a wrong key and an unreachable registrar instead of throwing.
    /// </summary>
    [Fact]
    public async Task TestConnection_GoodKeyWrongKeyAndDown_Answers()
    {
        var good = OpenSrsHarness.WithHeldDomain();
        var wrongKey = OpenSrsHarness.WithHeldDomain();
        var down = OpenSrsHarness.WithHeldDomain();
        down.Server.Override = _ => throw new HttpRequestException("down");

        var connected = await RegistrarContract.AssertTestConnectionAnswersAsync(
            good.Plugin,
            new RegistrarTestConnectionContext(OpenSrsHarness.Connection()));
        var refused = await RegistrarContract.AssertTestConnectionAnswersAsync(
            wrongKey.Plugin,
            new RegistrarTestConnectionContext(OpenSrsHarness.Connection("wrong-key")));
        var unreachable = await RegistrarContract.AssertTestConnectionAnswersAsync(
            down.Plugin,
            new RegistrarTestConnectionContext(OpenSrsHarness.Connection()));

        Assert.Equal(PanelConnectionOutcome.Connected, connected.Outcome);
        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, refused.Outcome);
        Assert.Equal(PanelConnectionOutcome.Unreachable, unreachable.Outcome);
    }
}

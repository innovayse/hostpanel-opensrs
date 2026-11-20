using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>The settings of a domain: nameservers, renewal flags, privacy, lock and the authorization code.</summary>
public sealed class OpenSrsSettingsTests
{
    /// <summary>Builds a switch for the held domain.</summary>
    /// <param name="enabled">The wanted state.</param>
    /// <returns>The context.</returns>
    private static RegistrarFlagContext Flag(bool enabled)
    {
        return new RegistrarFlagContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), enabled);
    }

    /// <summary>Builds a nameserver change for the held domain.</summary>
    /// <param name="servers">The wanted list.</param>
    /// <returns>The context.</returns>
    private static RegistrarNameserversContext Servers(params string[] servers)
    {
        return new RegistrarNameserversContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), servers);
    }

    /// <summary>The list the domain already has, in other capitals, is not written again.</summary>
    [Fact]
    public async Task SetNameservers_SameListInOtherCase_WritesNothing()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.SetNameserversAsync(
            Servers("NS1.example.test", "ns2.EXAMPLE.test"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, harness.Server.Count("ADVANCED_UPDATE_NAMESERVERS"));
    }

    /// <summary>The same servers in another order are a change, because the order is part of the list.</summary>
    [Fact]
    public async Task SetNameservers_OtherOrder_IsWritten()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.SetNameserversAsync(
            Servers("ns2.example.test", "ns1.example.test"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            new[] { "ns2.example.test", "ns1.example.test" },
            harness.Server.Find(OpenSrsHarness.Held)!.Nameservers);
    }

    /// <summary>
    /// An empty list, a blank entry or an entry with a control character is refused before anything is written.
    /// </summary>
    [Fact]
    public async Task SetNameservers_InvalidList_IsRefused()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var empty = await harness.Plugin.SetNameserversAsync(Servers(), CancellationToken.None);
        var blank = await harness.Plugin.SetNameserversAsync(Servers("ns1.example.test", " "), CancellationToken.None);
        var control = await harness.Plugin.SetNameserversAsync(
            Servers("ns1\u0007.example.test"),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.NameserverInvalid, empty.Reason);
        Assert.Equal(RegistrarRefusalReason.NameserverInvalid, blank.Reason);
        Assert.Equal(RegistrarRefusalReason.NameserverInvalid, control.Reason);
        Assert.Equal(0, harness.Server.Count("ADVANCED_UPDATE_NAMESERVERS"));
        Assert.Equal(
            new[] { "ns1.example.test", "ns2.example.test" },
            harness.Server.Find(OpenSrsHarness.Held)!.Nameservers);
    }

    /// <summary>
    /// A name OpenSRS rejects is answered with code 465, which depends on the command, so the change throws and the
    /// host retries instead of the order being refused for good.
    /// </summary>
    [Fact]
    public async Task SetNameservers_RejectedByOpenSrs_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.SetNameserversAsync(Servers("nodots"), CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Undecided, failure.Failure);
    }

    /// <summary>
    /// The nothing to do answer of a modification that raced with another is an already applied outcome.
    /// </summary>
    [Fact]
    public async Task SetAutoRenew_NothingToDo_IsAlreadyApplied()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "MODIFY"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(220, true, null))
            : null;

        var result = await harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
    }

    /// <summary>
    /// Switching renewal on clears the flag that lets the domain expire silently, and switching it off keeps that flag
    /// as it is.
    /// </summary>
    [Fact]
    public async Task SetAutoRenew_OnAndOff_ClearsOrKeepsTheSilentExpiryFlag()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Find(OpenSrsHarness.Held)!.LetExpire = true;

        await harness.Plugin.SetAutoRenewAsync(Flag(true), CancellationToken.None);
        var on = harness.Server.Requests.Last(request => request.Action == "MODIFY").Attributes;
        harness.Server.Find(OpenSrsHarness.Held)!.LetExpire = true;
        await harness.Plugin.SetAutoRenewAsync(Flag(false), CancellationToken.None);
        var off = harness.Server.Requests.Last(request => request.Action == "MODIFY").Attributes;

        Assert.Equal("0", on.Text("let_expire"));
        Assert.Equal("1", off.Text("let_expire"));
        Assert.False(harness.Server.Find(OpenSrsHarness.Held)!.AutoRenew);
    }

    /// <summary>A state OpenSRS is already switching to counts as reached.</summary>
    [Fact]
    public async Task SetWhoisPrivacy_AlreadySwitching_IsAlreadyApplied()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Find(OpenSrsHarness.Held)!.Privacy = "enabling";

        var result = await harness.Plugin.SetWhoisPrivacyAsync(Flag(true), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, harness.Server.Count("MODIFY"));
    }

    /// <summary>
    /// A top level domain without a lock is not supported by the lock switch, and is already prepared when an outgoing
    /// transfer starts.
    /// </summary>
    [Fact]
    public async Task Lock_TldWithoutALock_IsNotSupportedOrAlreadyPrepared()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Find(OpenSrsHarness.Held)!.LockSupported = false;

        var lockResult = await harness.Plugin.SetRegistrarLockAsync(Flag(true), CancellationToken.None);
        var outgoing = await harness.Plugin.InitiateOutgoingTransferAsync(
            OpenSrsHarness.DomainContext(),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, lockResult.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, outgoing.Outcome);
        Assert.Equal(0, harness.Server.Count("MODIFY"));
    }

    /// <summary>
    /// A lock that cannot be changed now is a refusal: as other for the switch and as not allowed for the transfer.
    /// </summary>
    [Fact]
    public async Task Lock_CannotBeChangedNow_IsRefused()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Find(OpenSrsHarness.Held)!.CanModifyLock = false;

        var lockResult = await harness.Plugin.SetRegistrarLockAsync(Flag(false), CancellationToken.None);
        var outgoing = await harness.Plugin.InitiateOutgoingTransferAsync(
            OpenSrsHarness.DomainContext(),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, lockResult.Reason);
        Assert.Equal(RegistrarRefusalReason.TransferNotAllowed, outgoing.Reason);
        Assert.True(harness.Server.Find(OpenSrsHarness.Held)!.Locked);
    }

    /// <summary>The authorization code is read, and a domain without one is not supported.</summary>
    [Fact]
    public async Task GetEppCode_ReadsTheCode_OrIsNotSupported()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var code = await harness.Plugin.GetEppCodeAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);
        harness.Server.Find(OpenSrsHarness.Held)!.AuthCode = string.Empty;
        var none = await harness.Plugin.GetEppCodeAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);

        Assert.Equal("SYNTH-AUTH-7Q2X", code.Value?.Code);
        Assert.Equal(PanelOperationOutcome.NotSupported, none.Outcome);
    }
}

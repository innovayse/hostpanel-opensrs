using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>
/// The account of a call: an account that is not configured is refused and asks OpenSRS nothing; the sandbox is never
/// the live API.
/// </summary>
public sealed class OpenSrsConnectionTests
{
    /// <summary>An account with no key is refused as access denied by every operation, and nothing is sent.</summary>
    [Fact]
    public async Task Operations_AccountWithoutAKey_AreRefusedAndSendNothing()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var account = OpenSrsHarness.Connection(key: null);
        var domain = OpenSrsHarness.Domain();
        var contact = OpenSrsHarness.SampleContact;
        var results = new[]
        {
            (await harness.Plugin.RegisterAsync(
                new RegistrarRegisterContext(account, "new.example", 1, false, false, [], contact),
                CancellationToken.None)).Reason,
            (await harness.Plugin.TransferAsync(
                new RegistrarTransferContext(account, "new.example", "code", false, contact),
                CancellationToken.None)).Reason,
            (await harness.Plugin.RenewAsync(
                new RegistrarRenewContext(account, domain, 1, null),
                CancellationToken.None)).Reason,
            (await harness.Plugin.CheckDomainActiveAsync(
                new RegistrarDomainContext(account, domain),
                CancellationToken.None)).Reason,
            (await harness.Plugin.CheckAvailabilityAsync(
                new RegistrarAvailabilityContext(account, "new.example"),
                CancellationToken.None)).Reason,
            (await harness.Plugin.GetEppCodeAsync(
                new RegistrarDomainContext(account, domain),
                CancellationToken.None)).Reason,
            (await harness.Plugin.GetContactAsync(
                new RegistrarDomainContext(account, domain),
                CancellationToken.None)).Reason,
            (await harness.Plugin.SetContactAsync(
                new RegistrarContactContext(account, domain, contact),
                CancellationToken.None)).Reason,
            (await harness.Plugin.SetNameserversAsync(
                new RegistrarNameserversContext(account, domain, ["ns1.example.test"]),
                CancellationToken.None)).Reason,
            (await harness.Plugin.SetAutoRenewAsync(
                new RegistrarFlagContext(account, domain, true),
                CancellationToken.None)).Reason,
            (await harness.Plugin.CancelTransferAsync(
                new RegistrarDomainContext(account, domain),
                CancellationToken.None)).Reason,
            (await harness.Plugin.InitiateOutgoingTransferAsync(
                new RegistrarDomainContext(account, domain),
                CancellationToken.None)).Reason,
        };

        Assert.All(results, reason => Assert.Equal(RegistrarRefusalReason.AccessDenied, reason));
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The connection test of an account that is not configured says so and sends nothing.</summary>
    [Fact]
    public async Task TestConnection_AccountWithoutAKey_IsNotConfigured()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(OpenSrsHarness.Connection(key: null)),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>A sandbox account is sent to the test API, and a live account to the live API.</summary>
    [Fact]
    public async Task Requests_LiveAndTestAccounts_GoToTheHostTheModeNames()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(OpenSrsHarness.Connection(testMode: true)),
            CancellationToken.None);
        await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(OpenSrsHarness.Connection(testMode: false)),
            CancellationToken.None);

        Assert.Equal(OpenSrsHosts.Test.Host, harness.Server.Requests[0].Address.Host);
        Assert.Equal(OpenSrsHosts.Live.Host, harness.Server.Requests[1].Address.Host);
    }

    /// <summary>
    /// An account that asks for the sandbox but saved the live address is refused, and nothing reaches the live host.
    /// </summary>
    [Fact]
    public async Task Operations_SandboxWithTheLiveAddress_AreRefusedAndSendNothing()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var account = OpenSrsHarness.Connection(testMode: true, apiUrl: OpenSrsHosts.Live.ToString());

        var result = await harness.Plugin.CheckAvailabilityAsync(
            new RegistrarAvailabilityContext(account, "new.example"),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A wrong key on an operation throws like any unfinished call, and only the connection test names it.
    /// </summary>
    [Fact]
    public async Task Operation_WrongKey_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var account = OpenSrsHarness.Connection("wrong-key");

        var failure = await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.SetAutoRenewAsync(
                new RegistrarFlagContext(account, OpenSrsHarness.Domain(), true),
                CancellationToken.None));

        Assert.Equal(OpenSrsApiFailure.Authentication, failure.Failure);
    }

    /// <summary>
    /// The connection test asks for the balance, which changes nothing, and says nothing about a version or a count.
    /// </summary>
    [Fact]
    public async Task TestConnection_Connected_ReadsTheBalanceOnly()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(OpenSrsHarness.Connection()),
            CancellationToken.None);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Null(result.Version);
        Assert.Null(result.AccountCount);
        Assert.Equal("GET_BALANCE", Assert.Single(harness.Server.Requests).Action);
    }

    /// <summary>
    /// An answer that is not a success, or a document that is not of the protocol, makes the connection unreachable,
    /// not an exception.
    /// </summary>
    [Fact]
    public async Task TestConnection_OddAnswers_AreUnreachable()
    {
        var refused = OpenSrsHarness.WithHeldDomain();
        refused.Server.Override = _ => FakeAnswer.Ok(FakeOpenSrsServer.Reply(400, false, null));
        var html = OpenSrsHarness.WithHeldDomain();
        html.Server.Override = _ => FakeAnswer.Ok("<html>maintenance</html>");
        var error = OpenSrsHarness.WithHeldDomain();
        error.Server.Override = _ => FakeAnswer.Status(System.Net.HttpStatusCode.BadGateway);
        var context = new RegistrarTestConnectionContext(OpenSrsHarness.Connection());

        Assert.Equal(
            PanelConnectionOutcome.Unreachable,
            (await refused.Plugin.TestConnectionAsync(context, CancellationToken.None)).Outcome);
        Assert.Equal(
            PanelConnectionOutcome.Unreachable,
            (await html.Plugin.TestConnectionAsync(context, CancellationToken.None)).Outcome);
        Assert.Equal(
            PanelConnectionOutcome.Unreachable,
            (await error.Plugin.TestConnectionAsync(context, CancellationToken.None)).Outcome);
    }
}

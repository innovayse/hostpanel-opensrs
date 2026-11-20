using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>The door every operation on a domain goes through: not configured, not held, or held.</summary>
public sealed class OpenSrsDomainGateTests
{
    /// <summary>Builds the gate over a fake OpenSRS.</summary>
    /// <param name="server">The fake OpenSRS.</param>
    /// <returns>The gate.</returns>
    private static OpenSrsDomainGate GateOver(FakeOpenSrsServer server)
    {
        return new OpenSrsDomainGate(new OpenSrsDirectory(OpenSrsHarness.Api(server)));
    }

    /// <summary>A change on a held domain runs and answers what the change answers.</summary>
    [Fact]
    public async Task ChangeAsync_HeldDomain_RunsTheChange()
    {
        var server = OpenSrsHarness.WithHeldDomain().Server;
        var ran = false;

        var result = await GateOver(server).ChangeAsync(
            OpenSrsHarness.Connection(),
            OpenSrsHarness.Domain(),
            held =>
            {
                ran = held.Name.Value == OpenSrsHarness.Held;
                return Task.FromResult(OperationResult<RegistrarRefusalReason>.Done());
            },
            CancellationToken.None);

        Assert.True(ran);
        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
    }

    /// <summary>A change on a domain the reseller does not hold is not found and never runs.</summary>
    [Fact]
    public async Task ChangeAsync_UnknownDomain_IsNotFoundWithoutRunning()
    {
        var ran = false;

        var result = await GateOver(new FakeOpenSrsServer()).ChangeAsync(
            OpenSrsHarness.Connection(),
            OpenSrsHarness.Domain(),
            _ =>
            {
                ran = true;
                return Task.FromResult(OperationResult<RegistrarRefusalReason>.Done());
            },
            CancellationToken.None);

        Assert.False(ran);
        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>An account with no key is refused as access denied and OpenSRS is not asked.</summary>
    [Fact]
    public async Task ChangeAsync_AccountWithoutKey_IsRefusedWithoutACall()
    {
        var server = OpenSrsHarness.WithHeldDomain().Server;

        var result = await GateOver(server).ChangeAsync(
            OpenSrsHarness.Connection(key: null),
            OpenSrsHarness.Domain(),
            _ => Task.FromResult(OperationResult<RegistrarRefusalReason>.Done()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
        Assert.Empty(server.Requests);
    }

    /// <summary>A name that is not a domain name is not found and OpenSRS is not asked.</summary>
    [Fact]
    public async Task ChangeAsync_NameThatIsNotADomain_IsNotFoundWithoutACall()
    {
        var server = OpenSrsHarness.WithHeldDomain().Server;

        var result = await GateOver(server).ChangeAsync(
            OpenSrsHarness.Connection(),
            new RegistrarDomain("not a domain", "not a domain"),
            _ => Task.FromResult(OperationResult<RegistrarRefusalReason>.Done()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Empty(server.Requests);
    }

    /// <summary>A read on a held domain runs and answers its value.</summary>
    [Fact]
    public async Task ReadAsync_HeldDomain_AnswersTheValue()
    {
        var server = OpenSrsHarness.WithHeldDomain().Server;

        var result = await GateOver(server).ReadAsync(
            OpenSrsHarness.Connection(),
            OpenSrsHarness.Domain(),
            held => Task.FromResult(ValueResult<string, RegistrarRefusalReason>.Done(held.Name.Value)),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(OpenSrsHarness.Held, result.Value);
    }

    /// <summary>A read on a domain the reseller does not hold is not found.</summary>
    [Fact]
    public async Task ReadAsync_UnknownDomain_IsNotFound()
    {
        var result = await GateOver(new FakeOpenSrsServer()).ReadAsync(
            OpenSrsHarness.Connection(),
            OpenSrsHarness.Domain(),
            _ => Task.FromResult(ValueResult<string, RegistrarRefusalReason>.Done("never")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>A read for an account with no key is refused as access denied.</summary>
    [Fact]
    public async Task ReadAsync_AccountWithoutKey_IsRefused()
    {
        var result = await GateOver(new FakeOpenSrsServer()).ReadAsync(
            OpenSrsHarness.Connection(key: null),
            OpenSrsHarness.Domain(),
            _ => Task.FromResult(ValueResult<string, RegistrarRefusalReason>.Done("never")),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.AccessDenied, result.Reason);
    }
}

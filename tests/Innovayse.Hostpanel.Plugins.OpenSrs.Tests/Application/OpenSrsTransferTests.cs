using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>Transfers in and out of the registrar.</summary>
public sealed class OpenSrsTransferTests
{
    /// <summary>The authorization code of the tests. Synthetic.</summary>
    private const string EppCode = "SYNTH-EPP-5521";

    /// <summary>Builds the transfer every test sends.</summary>
    /// <param name="name">The name.</param>
    /// <param name="eppCode">The authorization code, or <see langword="null"/> for the code of the tests.</param>
    /// <param name="contact">The contact, or <see langword="null"/> for the sample.</param>
    /// <returns>The context.</returns>
    private static RegistrarTransferContext Context(
        string name = "moved.example",
        string? eppCode = null,
        RegistrarContact? contact = null)
    {
        return new RegistrarTransferContext(
            OpenSrsHarness.Connection(),
            name,
            eppCode ?? EppCode,
            true,
            contact ?? OpenSrsHarness.SampleContact);
    }

    /// <summary>
    /// A transfer in carries the code and asks to be polled, because it is not complete when it is accepted.
    /// </summary>
    [Fact]
    public async Task Transfer_Accepted_AsksToBePolled()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());

        var result = await harness.Plugin.TransferAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(result.Value?.RequiresPolling);
        Assert.Null(result.Value?.ExpiresAt);
        var order = harness.Server.Requests.Single(request => request.Action == "SW_REGISTER").Attributes;
        Assert.Equal("transfer", order.Text("reg_type"));
        Assert.Equal(EppCode, order.Text("auth_info"));
    }

    /// <summary>A domain that cannot be transferred is refused with that reason before anything is ordered.</summary>
    [Fact]
    public async Task Transfer_NotTransferable_IsRefusedWithoutAnOrder()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.NotTransferable.Add("moved.example");

        var result = await harness.Plugin.TransferAsync(Context(), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.TransferNotAllowed, result.Reason);
        Assert.Equal(0, harness.Server.Count("SW_REGISTER"));
    }

    /// <summary>
    /// When the supplier of the top level domain is unavailable the check proves nothing, so the call throws.
    /// </summary>
    [Fact]
    public async Task Transfer_SupplierUnavailable_Throws()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var attributes = OpenSrsAssoc.Empty.With("noservice", "1").With("transferrable", "0").With("status", "undef");
        harness.Server.Override = request => request.Action == "CHECK_TRANSFER"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, attributes))
            : null;

        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.TransferAsync(Context(), CancellationToken.None));
        Assert.Equal(0, harness.Server.Count("SW_REGISTER"));
    }

    /// <summary>A domain the reseller already holds is the earlier attempt, so nothing is ordered.</summary>
    [Fact]
    public async Task Transfer_AlreadyHeld_IsAlreadyApplied()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.AddDomain("moved.example");

        var result = await harness.Plugin.TransferAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.False(result.Value?.RequiresPolling);
        Assert.Equal(0, harness.Server.Count("SW_REGISTER"));
    }

    /// <summary>A refusal with a clear code is an outcome, and a code the plugin does not classify throws.</summary>
    [Fact]
    public async Task Transfer_RefusedOrder_IsClassifiedOrThrows()
    {
        var blocked = new OpenSrsHarness(new FakeOpenSrsServer());
        blocked.Server.Override = request => request.Action == "SW_REGISTER"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(552, false, null))
            : null;
        var unknown = new OpenSrsHarness(new FakeOpenSrsServer());
        unknown.Server.Override = request => request.Action == "SW_REGISTER"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(465, false, null))
            : null;

        var refused = await blocked.Plugin.TransferAsync(Context(), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.TransferNotAllowed, refused.Reason);
        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => unknown.Plugin.TransferAsync(Context(), CancellationToken.None));
    }

    /// <summary>The pending order turns into an active one when the domain arrives, with its expiry.</summary>
    [Fact]
    public async Task CheckDomainActive_PendingThenArrived_ChangesFromPollingToActive()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        await harness.Plugin.TransferAsync(Context(), CancellationToken.None);

        var waiting = await harness.Plugin.CheckDomainActiveAsync(
            OpenSrsHarness.DomainContext("moved.example"),
            CancellationToken.None);
        harness.Server.AddDomain("moved.example");
        var arrived = await harness.Plugin.CheckDomainActiveAsync(
            OpenSrsHarness.DomainContext("moved.example"),
            CancellationToken.None);

        Assert.True(waiting.Value?.RequiresPolling);
        Assert.False(arrived.Value?.RequiresPolling);
        Assert.NotNull(arrived.Value?.ExpiresAt);
    }

    /// <summary>A transfer that waits for OpenSRS staff or the registry can no longer be cancelled.</summary>
    [Fact]
    public async Task CancelTransfer_PastOwnerApproval_IsRefused()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.TransferStatus["moved.example"] = "pending_registry";

        var result = await harness.Plugin.CancelTransferAsync(
            OpenSrsHarness.DomainContext("moved.example"),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.TransferNotAllowed, result.Reason);
        Assert.Equal(0, harness.Server.Count("CANCEL_TRANSFER"));
    }

    /// <summary>The cancel names the reseller of the connection.</summary>
    [Fact]
    public async Task CancelTransfer_PendingOwner_NamesTheReseller()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        harness.Server.TransferStatus["moved.example"] = "pending_owner";

        var result = await harness.Plugin.CancelTransferAsync(
            OpenSrsHarness.DomainContext("moved.example"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(
            FakeOpenSrsServer.Username,
            harness.Server.Requests.Single(request => request.Action == "CANCEL_TRANSFER").Attributes.Text("reseller"));
    }

    /// <summary>
    /// A contact or an authorization code that holds a character XML cannot carry is refused before anything is sent.
    /// </summary>
    [Fact]
    public async Task Transfer_UnsendableInput_IsRefusedWithoutSending()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var badContact = Context(contact: OpenSrsHarness.SampleContact with { Phone = "+1\u0007" });
        var badCode = Context(eppCode: "CODE\u0007");

        var contact = await harness.Plugin.TransferAsync(badContact, CancellationToken.None);
        var code = await harness.Plugin.TransferAsync(badCode, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.ContactInvalid, contact.Reason);
        Assert.Equal(RegistrarRefusalReason.TransferNotAllowed, code.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The contacts of the other roles are sent with a transfer, the technical one only when given.</summary>
    [Fact]
    public async Task Transfer_WithRoleContacts_SendsEveryRole()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var context = Context() with
        {
            RoleContacts = new RegistrarRoleContacts(
                OpenSrsHarness.SampleContact with { City = "Admin City" },
                OpenSrsHarness.SampleContact with { City = "Tech City" },
                null),
        };

        await harness.Plugin.TransferAsync(context, CancellationToken.None);

        var attributes = harness.Server.Requests.Single(request => request.Action == "SW_REGISTER").Attributes;
        var set = attributes.Assoc("contact_set")!;
        Assert.Equal("1", attributes.Text("custom_tech_contact"));
        Assert.Equal("Admin City", set.Assoc("admin")!.Text("city"));
        Assert.Equal("Tech City", set.Assoc("tech")!.Text("city"));
    }

    /// <summary>A transfer that carries registry data the plugin does not send is refused before anything is sent.</summary>
    [Fact]
    public async Task Transfer_WithExtendedAttributes_IsRefusedWithoutSending()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var context = Context() with
        {
            ExtendedAttributes = new Dictionary<string, string> { ["legal_type"] = "CCT" },
        };

        var result = await harness.Plugin.TransferAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }
}

using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>The registrant contact.</summary>
public sealed class OpenSrsContactTests
{
    /// <summary>Builds a contact change for the held domain.</summary>
    /// <param name="contact">The contact.</param>
    /// <returns>The context.</returns>
    private static RegistrarContactContext Change(RegistrarContact contact)
    {
        return new RegistrarContactContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), contact);
    }

    /// <summary>The contact OpenSRS holds is read back in the form of the host.</summary>
    [Fact]
    public async Task GetContact_HeldDomain_ReadsTheOwner()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.GetContactAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(OpenSrsHarness.SampleContact, result.Value);
    }

    /// <summary>A domain whose answer has no contact set has no contact.</summary>
    [Fact]
    public async Task GetContact_NoContactSet_IsNotFound()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var attributes = OpenSrsAssoc.Empty
            .With("sponsoring_rsp", "1")
            .With("expiredate", "2027-03-04 12:00:00")
            .With("auto_renew", "0")
            .With("let_expire", "0");
        harness.Server.Override = request => request.Action == "GET"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, attributes))
            : null;

        var result = await harness.Plugin.GetContactAsync(OpenSrsHarness.DomainContext(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A contact that differs is written to the owner and to the administrative and billing contacts with it.
    /// </summary>
    [Fact]
    public async Task SetContact_Different_IsWritten()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.SetContactAsync(
            Change(OpenSrsHarness.SampleContact with { City = "Another City" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var modify = harness.Server.Requests.Single(request => request.Action == "MODIFY");
        var set = modify.Attributes.Assoc("contact_set")!;
        Assert.Equal("Another City", set.Assoc("owner")!.Text("city"));
        Assert.Equal("Another City", set.Assoc("admin")!.Text("city"));
        Assert.Equal("Another City", set.Assoc("billing")!.Text("city"));
        Assert.Null(set.Get("tech"));
    }

    /// <summary>
    /// Contacts the host sends for the other roles are written to those roles, and the technical contact is written
    /// only because the host sent one.
    /// </summary>
    [Fact]
    public async Task SetContact_WithRoleContacts_WritesEveryRole()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var context = new RegistrarContactContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), OpenSrsHarness.SampleContact)
        {
            RoleContacts = new RegistrarRoleContacts(
                OpenSrsHarness.SampleContact with { City = "Admin City" },
                OpenSrsHarness.SampleContact with { City = "Tech City" },
                null),
        };

        var result = await harness.Plugin.SetContactAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var set = harness.Server.Requests.Single(request => request.Action == "MODIFY").Attributes.Assoc("contact_set")!;
        Assert.Equal("Admin City", set.Assoc("admin")!.Text("city"));
        Assert.Equal("Tech City", set.Assoc("tech")!.Text("city"));
        Assert.Equal(OpenSrsHarness.SampleContact.City, set.Assoc("billing")!.Text("city"));
    }

    /// <summary>
    /// A contact whose number the host parsed is written in the form OpenSRS takes, and a repeat of the change writes
    /// nothing the second time.
    /// </summary>
    [Fact]
    public async Task SetContact_ParsedPhone_IsWrittenInEppFormOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var contact = OpenSrsHarness.SampleContact with
        {
            Phone = "(374) 10 123456",
            PhoneNumber = RegistrarPhone.Create(374, "10123456"),
        };

        var first = await harness.Plugin.SetContactAsync(Change(contact), CancellationToken.None);
        var second = await harness.Plugin.SetContactAsync(Change(contact), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        var set = harness.Server.Requests.Single(request => request.Action == "MODIFY").Attributes.Assoc("contact_set")!;
        Assert.Equal("+374.10123456", set.Assoc("owner")!.Text("phone"));
    }

    /// <summary>Repeating a change of the role contacts writes nothing the second time.</summary>
    [Fact]
    public async Task SetContact_RoleContactsTwice_WritesOnce()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var context = new RegistrarContactContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), OpenSrsHarness.SampleContact)
        {
            RoleContacts = new RegistrarRoleContacts(
                OpenSrsHarness.SampleContact with { City = "Admin City" },
                OpenSrsHarness.SampleContact with { City = "Tech City" },
                OpenSrsHarness.SampleContact with { City = "Billing City" }),
        };

        var first = await harness.Plugin.SetContactAsync(context, CancellationToken.None);
        var second = await harness.Plugin.SetContactAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal(1, harness.Server.Count("MODIFY"));
    }

    /// <summary>A role contact that differs from the held one is written even when the registrant is unchanged.</summary>
    [Fact]
    public async Task SetContact_OnlyAdminDiffers_IsWritten()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var context = new RegistrarContactContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), OpenSrsHarness.SampleContact)
        {
            RoleContacts = new RegistrarRoleContacts(OpenSrsHarness.SampleContact with { City = "Admin City" }, null, null),
        };

        var result = await harness.Plugin.SetContactAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, harness.Server.Count("MODIFY"));
    }

    /// <summary>A role contact that holds a character XML cannot carry is refused and nothing is written.</summary>
    [Fact]
    public async Task SetContact_RoleContactWithControlCharacter_IsRefusedWithoutWriting()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var context = new RegistrarContactContext(OpenSrsHarness.Connection(), OpenSrsHarness.Domain(), OpenSrsHarness.SampleContact)
        {
            RoleContacts = new RegistrarRoleContacts(null, null, OpenSrsHarness.SampleContact with { City = "Bad\u0007City" }),
        };

        var result = await harness.Plugin.SetContactAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.ContactInvalid, result.Reason);
        Assert.Equal(0, harness.Server.Count("MODIFY"));
    }

    /// <summary>The contact OpenSRS already holds, written with stray blanks, is not written again.</summary>
    [Fact]
    public async Task SetContact_SameWithBlanks_WritesNothing()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.SetContactAsync(
            Change(OpenSrsHarness.SampleContact with { FirstName = " Example ", Address2 = "  " }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, harness.Server.Count("MODIFY"));
    }

    /// <summary>A rejection for the domain inside a successful answer is read, and is not taken for success.</summary>
    [Fact]
    public async Task SetContact_RejectedInTheDetails_IsRefused()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var details = OpenSrsAssoc.Empty.With(OpenSrsHarness.Held, OpenSrsAssoc.Empty.With("response_code", "470"));
        harness.Server.Override = request => request.Action == "MODIFY"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, OpenSrsAssoc.Empty.With("details", details)))
            : null;

        var result = await harness.Plugin.SetContactAsync(
            Change(OpenSrsHarness.SampleContact with { City = "Another City" }),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.ContactInvalid, result.Reason);
    }

    /// <summary>
    /// A top level refusal for the contact is classified, and a success without the entry for the domain throws.
    /// </summary>
    [Fact]
    public async Task SetContact_TopLevelRefusalOrMissingDetails_ClassifiedOrThrows()
    {
        var refused = OpenSrsHarness.WithHeldDomain();
        refused.Server.Override = request => request.Action == "MODIFY"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(420, false, null))
            : null;
        var bare = OpenSrsHarness.WithHeldDomain();
        bare.Server.Override = request => request.Action == "MODIFY"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(200, true, null))
            : null;
        var changed = OpenSrsHarness.SampleContact with { City = "Another City" };

        var result = await refused.Plugin.SetContactAsync(Change(changed), CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.ContactInvalid, result.Reason);
        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => bare.Plugin.SetContactAsync(Change(changed), CancellationToken.None));
    }

    /// <summary>
    /// A contact that holds a character XML cannot carry is refused as an invalid contact and nothing is written.
    /// </summary>
    [Fact]
    public async Task SetContact_ControlCharacter_IsRefusedWithoutWriting()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.SetContactAsync(
            Change(OpenSrsHarness.SampleContact with { FirstName = "Exa\u0007mple" }),
            CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.ContactInvalid, result.Reason);
        Assert.Equal(0, harness.Server.Count("MODIFY"));
    }

    /// <summary>
    /// Code 465 depends on the command and the published pages disagree about it, so a contact change answered with it
    /// throws, and is not refused for good.
    /// </summary>
    [Fact]
    public async Task SetContact_InvalidDataCode_Throws()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        harness.Server.Override = request => request.Action == "MODIFY"
            ? FakeAnswer.Ok(FakeOpenSrsServer.Reply(465, false, null))
            : null;

        await Assert.ThrowsAsync<OpenSrsApiException>(
            () => harness.Plugin.SetContactAsync(
                Change(OpenSrsHarness.SampleContact with { City = "Another City" }),
                CancellationToken.None));
    }
}

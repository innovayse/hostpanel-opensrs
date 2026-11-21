using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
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
    /// <param name="nameservers">The nameservers, or <see langword="null"/> for two good ones.</param>
    /// <param name="contact">The contact, or <see langword="null"/> for the sample.</param>
    /// <returns>The context.</returns>
    private static RegistrarRegisterContext Context(
        string name = "new.example",
        int years = 1,
        IReadOnlyList<string>? nameservers = null,
        RegistrarContact? contact = null)
    {
        return new RegistrarRegisterContext(
            OpenSrsHarness.Connection(),
            name,
            years,
            true,
            false,
            nameservers ?? ["NS1.Example.Test", "ns2.example.test"],
            contact ?? OpenSrsHarness.SampleContact);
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
        Assert.Equal(0, harness.Server.Count("CHECK_TRANSFER"));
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

    /// <summary>
    /// A contact that holds a character XML cannot carry is refused as an invalid contact before anything is sent,
    /// instead of failing the call again and again.
    /// </summary>
    [Fact]
    public async Task Register_ContactWithAControlCharacter_IsRefusedWithoutSending()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var context = Context(contact: OpenSrsHarness.SampleContact with { City = "Example\u0007City" });

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.ContactInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A blank nameserver, or one with a control character, is refused as an invalid nameserver before anything is
    /// sent, the same way a change of the nameservers refuses it.
    /// </summary>
    /// <param name="bad">The bad entry.</param>
    [Theory]
    [InlineData(" ")]
    [InlineData("ns2\u0007.example.test")]
    public async Task Register_BadNameserver_IsRefusedWithoutSending(string bad)
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var context = Context(nameservers: ["ns1.example.test", bad]);

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.NameserverInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// The contacts of the other roles are registered as given, the technical contact is used only because the host
    /// sent one, and a role without a contact gets the registrant.
    /// </summary>
    [Fact]
    public async Task Register_WithRoleContacts_SendsEveryRole()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var context = Context() with
        {
            RoleContacts = new RegistrarRoleContacts(
                OpenSrsHarness.SampleContact with { City = "Admin City" },
                OpenSrsHarness.SampleContact with { City = "Tech City" },
                null),
        };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var attributes = harness.Server.Requests.Single(request => request.Action == "SW_REGISTER").Attributes;
        var set = attributes.Assoc("contact_set")!;
        Assert.Equal("1", attributes.Text("custom_tech_contact"));
        Assert.Equal("Admin City", set.Assoc("admin")!.Text("city"));
        Assert.Equal("Tech City", set.Assoc("tech")!.Text("city"));
        Assert.Equal(OpenSrsHarness.SampleContact.City, set.Assoc("billing")!.Text("city"));
    }

    /// <summary>Without a technical contact the technical contact of the reseller stays.</summary>
    [Fact]
    public async Task Register_WithoutTechnicalContact_KeepsTheResellersTechnicalContact()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());

        await harness.Plugin.RegisterAsync(Context(), CancellationToken.None);

        var attributes = harness.Server.Requests.Single(request => request.Action == "SW_REGISTER").Attributes;
        Assert.Equal("0", attributes.Text("custom_tech_contact"));
        Assert.Null(attributes.Assoc("contact_set")!.Get("tech"));
    }

    /// <summary>A role contact that holds a character XML cannot carry is refused before anything is sent.</summary>
    [Fact]
    public async Task Register_RoleContactWithAControlCharacter_IsRefusedWithoutSending()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var context = Context() with
        {
            RoleContacts = new RegistrarRoleContacts(
                null,
                OpenSrsHarness.SampleContact with { City = "Bad\u0007City" },
                null),
        };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(RegistrarRefusalReason.ContactInvalid, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>
    /// A registration that carries registry data the plugin does not send is refused before anything is sent, and is
    /// never registered without it.
    /// </summary>
    [Fact]
    public async Task Register_WithExtendedAttributes_IsRefusedWithoutSending()
    {
        var harness = new OpenSrsHarness(new FakeOpenSrsServer());
        var context = Context() with
        {
            ExtendedAttributes = new Dictionary<string, string> { ["legal_type"] = "CCT" },
        };

        var result = await harness.Plugin.RegisterAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(RegistrarRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Server.Requests);
    }
}

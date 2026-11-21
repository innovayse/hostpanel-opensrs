using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application.Protocol;

/// <summary>
/// How the answers that need more than a flag are classified: from the code and structured items, never from the text.
/// </summary>
public sealed class OpenSrsReplyReaderTests
{
    /// <summary>Builds an answer.</summary>
    /// <param name="success">Whether the command succeeded.</param>
    /// <param name="code">The response code.</param>
    /// <param name="attributes">The attributes, or <see langword="null"/>.</param>
    /// <returns>The answer.</returns>
    private static OpenSrsReply Reply(bool success, int code, OpenSrsAssoc? attributes = null)
    {
        return new OpenSrsReply(success, code, attributes ?? OpenSrsAssoc.Empty);
    }

    /// <summary>The lookups of the published examples are classified.</summary>
    [Fact]
    public void Lookup_PublishedAnswers_AreClassified()
    {
        Assert.Equal(
            OpenSrsLookupOutcome.Available,
            OpenSrsReplyReader.Lookup(Reply(true, 210, OpenSrsAssoc.Empty.With("status", "available"))));
        Assert.Equal(
            OpenSrsLookupOutcome.Taken,
            OpenSrsReplyReader.Lookup(Reply(true, 211, OpenSrsAssoc.Empty.With("status", "taken"))));
        Assert.Equal(OpenSrsLookupOutcome.WaitingRegistration, OpenSrsReplyReader.Lookup(Reply(true, 221)));
        Assert.Equal(OpenSrsLookupOutcome.NotServiced, OpenSrsReplyReader.Lookup(Reply(false, 701)));
    }

    /// <summary>A premium name that is offered is not treated as available.</summary>
    [Fact]
    public void Lookup_PremiumName_IsPremium()
    {
        var attributes = OpenSrsAssoc.Empty.With("status", "available").With("reason", "Premium Name");

        Assert.Equal(OpenSrsLookupOutcome.Premium, OpenSrsReplyReader.Lookup(Reply(true, 210, attributes)));
    }

    /// <summary>A code and a status that disagree, and any code the plugin does not know, are undecided.</summary>
    [Fact]
    public void Lookup_ContradictionOrUnknownCode_IsUndecided()
    {
        Assert.Equal(
            OpenSrsLookupOutcome.Undecided,
            OpenSrsReplyReader.Lookup(Reply(true, 210, OpenSrsAssoc.Empty.With("status", "taken"))));
        Assert.Equal(OpenSrsLookupOutcome.Undecided, OpenSrsReplyReader.Lookup(Reply(true, 210)));
        Assert.Equal(OpenSrsLookupOutcome.Undecided, OpenSrsReplyReader.Lookup(Reply(false, 400)));
        Assert.Equal(OpenSrsLookupOutcome.Undecided, OpenSrsReplyReader.Lookup(Reply(true, 300)));
    }

    /// <summary>
    /// The answers to an order are classified, and a queued order is never taken for a completed one.
    /// </summary>
    [Fact]
    public void Registration_Answers_AreClassified()
    {
        Assert.Equal(OpenSrsRegistrationOutcome.Completed, OpenSrsReplyReader.Registration(Reply(true, 200)));
        Assert.Equal(OpenSrsRegistrationOutcome.Pending, OpenSrsReplyReader.Registration(Reply(true, 250)));
        Assert.Equal(
            OpenSrsRegistrationOutcome.Pending,
            OpenSrsReplyReader.Registration(Reply(true, 200, OpenSrsAssoc.Empty.With("async_reason", "general"))));
        Assert.Equal(
            OpenSrsRegistrationOutcome.Queued,
            OpenSrsReplyReader.Registration(Reply(true, 200, OpenSrsAssoc.Empty.With("forced_pending", "1"))));
        Assert.Equal(
            OpenSrsRegistrationOutcome.Completed,
            OpenSrsReplyReader.Registration(Reply(true, 200, OpenSrsAssoc.Empty.With("forced_pending", "0"))));
        Assert.Equal(OpenSrsRegistrationOutcome.Rejected, OpenSrsReplyReader.Registration(Reply(false, 440)));
        Assert.Equal(OpenSrsRegistrationOutcome.Undecided, OpenSrsReplyReader.Registration(Reply(true, 300)));
    }

    /// <summary>
    /// WHOIS privacy counts as on while it is being switched on and as off while it is being switched off.
    /// </summary>
    [Fact]
    public void PrivacyEnabled_States_AreRead()
    {
        Assert.True(OpenSrsReplyReader.PrivacyEnabled(Reply(true, 200, OpenSrsAssoc.Empty.With("state", "enabled"))));
        Assert.True(OpenSrsReplyReader.PrivacyEnabled(Reply(true, 200, OpenSrsAssoc.Empty.With("state", "enabling"))));
        Assert.False(OpenSrsReplyReader.PrivacyEnabled(Reply(true, 200, OpenSrsAssoc.Empty.With("state", "disabled"))));
        Assert.False(
            OpenSrsReplyReader.PrivacyEnabled(Reply(true, 200, OpenSrsAssoc.Empty.With("state", "disabling"))));
        Assert.Null(OpenSrsReplyReader.PrivacyEnabled(Reply(true, 200, OpenSrsAssoc.Empty.With("state", "unknown"))));
        Assert.Null(OpenSrsReplyReader.PrivacyEnabled(Reply(false, 400)));
    }

    /// <summary>Builds the answer to a list of orders.</summary>
    /// <param name="orders">The orders, each with its items.</param>
    /// <returns>The answer.</returns>
    private static OpenSrsReply Orders(params OpenSrsAssoc[] orders)
    {
        var list = new OpenSrsList(orders.Cast<OpenSrsValue>().ToList());
        return Reply(true, 200, OpenSrsAssoc.Empty.With("orders", list));
    }

    /// <summary>Builds one order of the list.</summary>
    /// <param name="status">The status of the order.</param>
    /// <param name="type">The kind of the order.</param>
    /// <param name="domain">The domain of the order.</param>
    /// <returns>The order.</returns>
    private static OpenSrsAssoc Order(string status, string type = "new", string domain = "example.com")
    {
        return OpenSrsAssoc.Empty.With("status", status).With("type", type).With("domain", domain);
    }

    /// <summary>The statuses that mean OpenSRS still works on an order count, the others do not.</summary>
    /// <param name="status">The status of the order.</param>
    /// <param name="expected">Whether the order counts as waiting.</param>
    [Theory]
    [InlineData("pending", true)]
    [InlineData("waiting", true)]
    [InlineData("pending_fax", true)]
    [InlineData("ca_owner_approval", true)]
    [InlineData("completed", false)]
    [InlineData("cancelled", false)]
    public void HasPendingOrder_OrderStatus_DecidesWhetherItWaits(string status, bool expected)
    {
        var name = OpenSrsDomainName.Parse("example.com")!;

        Assert.Equal(expected, OpenSrsReplyReader.HasPendingOrder(Orders(Order(status)), name, ["new"]));
    }

    /// <summary>A waiting order of another kind, or of another domain, is not the one asked about.</summary>
    [Fact]
    public void HasPendingOrder_OtherKindOrOtherDomain_DoesNotCount()
    {
        var name = OpenSrsDomainName.Parse("example.com")!;

        Assert.False(OpenSrsReplyReader.HasPendingOrder(Orders(Order("pending", "renew")), name, ["new"]));
        Assert.False(
            OpenSrsReplyReader.HasPendingOrder(Orders(Order("pending", domain: "other.example")), name, ["new"]));
        Assert.True(
            OpenSrsReplyReader.HasPendingOrder(
                Orders(Order("pending", "transfer", "EXAMPLE.com")),
                name,
                ["new", "transfer"]));
    }

    /// <summary>
    /// A waiting order that does not say its kind or its domain cannot be told from the one asked about, so the answer
    /// is undecided; a match elsewhere in the list still decides.
    /// </summary>
    [Fact]
    public void HasPendingOrder_WaitingOrderWithoutKindOrDomain_IsUndecided()
    {
        var name = OpenSrsDomainName.Parse("example.com")!;
        var withoutKind = OpenSrsAssoc.Empty.With("status", "pending").With("domain", "example.com");
        var withoutDomain = OpenSrsAssoc.Empty.With("status", "pending").With("type", "new");

        Assert.Null(OpenSrsReplyReader.HasPendingOrder(Orders(withoutKind), name, ["new"]));
        Assert.Null(OpenSrsReplyReader.HasPendingOrder(Orders(withoutDomain), name, ["new"]));
        Assert.True(OpenSrsReplyReader.HasPendingOrder(Orders(withoutKind, Order("pending")), name, ["new"]));
    }

    /// <summary>An answer without orders has none waiting, and an answer that is no success is undecided.</summary>
    [Fact]
    public void HasPendingOrder_NoOrdersOrNoSuccess_IsFalseOrNull()
    {
        var name = OpenSrsDomainName.Parse("example.com")!;

        Assert.False(OpenSrsReplyReader.HasPendingOrder(Reply(true, 200), name, ["new"]));
        Assert.Null(OpenSrsReplyReader.HasPendingOrder(Reply(false, 400), name, ["new"]));
    }

    /// <summary>The state of a transfer is read from its status, and an unknown status is not guessed at.</summary>
    [Fact]
    public void TransferState_Statuses_AreRead()
    {
        var pendingAttributes = OpenSrsAssoc.Empty.With("status", "pending_registry").With("transferrable", "0");
        var openAttributes = OpenSrsAssoc.Empty.With("status", "undef").With("transferrable", "1");
        var pending = OpenSrsTransferState.From(Reply(true, 200, pendingAttributes));
        var open = OpenSrsTransferState.From(Reply(true, 200, openAttributes));

        Assert.NotNull(pending);
        Assert.True(pending.IsPending);
        Assert.False(pending.Transferable);
        Assert.NotNull(open);
        Assert.False(open.IsPending);
        Assert.True(open.Transferable);
        Assert.Null(OpenSrsTransferState.From(Reply(true, 200, OpenSrsAssoc.Empty.With("status", "something-new"))));
        Assert.Null(OpenSrsTransferState.From(Reply(false, 400)));
    }

    /// <summary>The lock state needs all three flags.</summary>
    [Fact]
    public void LockState_MissingFlag_IsNull()
    {
        var full = OpenSrsAssoc.Empty.With("lock_state", "1").With("domain_supports", "1").With("can_modify", "0");

        var state = OpenSrsLockState.From(Reply(true, 200, full));

        Assert.NotNull(state);
        Assert.True(state.Locked);
        Assert.True(state.Supported);
        Assert.False(state.CanModify);
        Assert.Null(OpenSrsLockState.From(Reply(true, 200, OpenSrsAssoc.Empty.With("lock_state", "1"))));
    }

    /// <summary>
    /// The all_info answer is read: nameservers in the order of their positions, lower case, and the contact of every role.
    /// </summary>
    [Fact]
    public void DomainInfo_AllInfo_IsRead()
    {
        var servers = new OpenSrsList(
        [
            OpenSrsAssoc.Empty.With("name", "NS2.Example.Test").With("sort_order", "2"),
            OpenSrsAssoc.Empty.With("name", "ns1.example.test").With("sort_order", "1"),
        ]);
        var attributes = OpenSrsAssoc.Empty
            .With("sponsoring_rsp", "1")
            .With("expiredate", "2027-03-04 12:00:00")
            .With("auto_renew", "1")
            .With("let_expire", "0")
            .With("nameserver_list", servers)
            .With(
                "contact_set",
                OpenSrsAssoc.Empty
                    .With("owner", OpenSrsAssoc.Empty.With("first_name", "x"))
                    .With("admin", OpenSrsAssoc.Empty.With("first_name", "y"))
                    .With("tech", OpenSrsAssoc.Empty.With("first_name", "z")));

        var info = OpenSrsDomainInfo.From(Reply(true, 200, attributes));

        Assert.NotNull(info);
        Assert.True(info.IsSponsored);
        Assert.Equal(new DateTimeOffset(2027, 3, 4, 12, 0, 0, TimeSpan.Zero), info.ExpiresAt);
        Assert.True(info.AutoRenew);
        Assert.False(info.LetExpire);
        Assert.Equal(new[] { "ns1.example.test", "ns2.example.test" }, info.Nameservers);
        Assert.NotNull(info.Owner);
        Assert.NotNull(info.Admin);
        Assert.Null(info.Billing);
        Assert.NotNull(info.Tech);
        Assert.Null(OpenSrsDomainInfo.From(Reply(true, 200)));
    }
}

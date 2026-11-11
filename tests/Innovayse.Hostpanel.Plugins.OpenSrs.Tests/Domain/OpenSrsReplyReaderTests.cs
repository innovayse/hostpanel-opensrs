using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Domain;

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

    /// <summary>A pending order is found among the orders of a domain.</summary>
    [Fact]
    public void HasPendingOrder_Orders_AreRead()
    {
        static OpenSrsReply WithStatus(string status)
        {
            var orders = new OpenSrsList([OpenSrsAssoc.Empty.With("status", status)]);
            return new OpenSrsReply(true, 200, OpenSrsAssoc.Empty.With("orders", orders));
        }

        Assert.True(OpenSrsReplyReader.HasPendingOrder(WithStatus("pending")));
        Assert.True(OpenSrsReplyReader.HasPendingOrder(WithStatus("waiting")));
        Assert.False(OpenSrsReplyReader.HasPendingOrder(WithStatus("completed")));
        Assert.False(OpenSrsReplyReader.HasPendingOrder(Reply(true, 200)));
        Assert.Null(OpenSrsReplyReader.HasPendingOrder(Reply(false, 400)));
    }

    /// <summary>The state of a transfer is read from its status, and an unknown status is not guessed at.</summary>
    [Fact]
    public void TransferState_Statuses_AreRead()
    {
        var pending = OpenSrsTransferState.From(
            Reply(true, 200, OpenSrsAssoc.Empty.With("status", "pending_registry").With("transferrable", "0")));
        var open = OpenSrsTransferState.From(
            Reply(true, 200, OpenSrsAssoc.Empty.With("status", "undef").With("transferrable", "1")));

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
    /// The all_info answer is read: nameservers in the order of their positions, lower case, and the owner contact.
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
            .With("contact_set", OpenSrsAssoc.Empty.With("owner", OpenSrsAssoc.Empty.With("first_name", "x")));

        var info = OpenSrsDomainInfo.From(Reply(true, 200, attributes));

        Assert.NotNull(info);
        Assert.True(info.IsSponsored);
        Assert.Equal(new DateTimeOffset(2027, 3, 4, 12, 0, 0, TimeSpan.Zero), info.ExpiresAt);
        Assert.True(info.AutoRenew);
        Assert.False(info.LetExpire);
        Assert.Equal(new[] { "ns1.example.test", "ns2.example.test" }, info.Nameservers);
        Assert.NotNull(info.Owner);
        Assert.Null(OpenSrsDomainInfo.From(Reply(true, 200)));
    }
}

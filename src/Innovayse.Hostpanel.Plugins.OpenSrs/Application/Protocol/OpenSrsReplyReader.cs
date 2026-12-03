using System.Globalization;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// Classifies the answers of OpenSRS that need more than a flag. Every method answers from the response code and from
/// structured items, never from the response text, and answers "undecided" for what it does not know.
/// </summary>
internal static class OpenSrsReplyReader
{
    /// <summary>The order statuses that mean OpenSRS still works on an order.</summary>
    private static readonly string[] PendingOrderStatuses =
    [
        OpenSrsTokens.OrderPending,
        OpenSrsTokens.OrderWaiting,
        OpenSrsTokens.OrderPendingFax,
        OpenSrsTokens.OrderOwnerApproval,
    ];

    /// <summary>Classifies the answer to a lookup.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns>What the lookup says.</returns>
    public static OpenSrsLookupOutcome Lookup(OpenSrsReply reply)
    {
        if (!reply.IsSuccess)
        {
            return reply.Is(OpenSrsResponseCode.TldNotServiced)
                ? OpenSrsLookupOutcome.NotServiced
                : OpenSrsLookupOutcome.Undecided;
        }

        var status = reply.Attributes.Text(OpenSrsKeys.Status);
        var premium = reply.Attributes.Text(OpenSrsKeys.Reason) == OpenSrsTokens.PremiumName;
        if (reply.Is(OpenSrsResponseCode.DomainAvailable) && status == OpenSrsTokens.Available)
        {
            return premium ? OpenSrsLookupOutcome.Premium : OpenSrsLookupOutcome.Available;
        }

        if (reply.Is(OpenSrsResponseCode.DomainTaken) && status == OpenSrsTokens.Taken)
        {
            return OpenSrsLookupOutcome.Taken;
        }

        return reply.Is(OpenSrsResponseCode.WaitingRegistration)
            ? OpenSrsLookupOutcome.WaitingRegistration
            : OpenSrsLookupOutcome.Undecided;
    }

    /// <summary>Classifies the answer to a registration or transfer order.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns>What the answer says about the order.</returns>
    public static OpenSrsRegistrationOutcome Registration(OpenSrsReply reply)
    {
        if (!reply.IsSuccess)
        {
            return OpenSrsRegistrationOutcome.Rejected;
        }

        var forced = reply.Attributes.Text(OpenSrsKeys.ForcedPending);
        if (forced is not null && OpenSrsFlags.Read(forced) != false)
        {
            return OpenSrsRegistrationOutcome.Queued;
        }

        if (reply.Is(OpenSrsResponseCode.AcceptedForProcessing))
        {
            return OpenSrsRegistrationOutcome.Pending;
        }

        if (reply.Is(OpenSrsResponseCode.Success))
        {
            return reply.Attributes.Text(OpenSrsKeys.AsyncReason) is null
                ? OpenSrsRegistrationOutcome.Completed
                : OpenSrsRegistrationOutcome.Pending;
        }

        return OpenSrsRegistrationOutcome.Undecided;
    }

    /// <summary>Reads whether WHOIS privacy is on, or is being switched on.</summary>
    /// <param name="reply">The answer to a WHOIS privacy query.</param>
    /// <returns>
    /// <see langword="true"/> for enabled or enabling, <see langword="false"/> for disabled or disabling and
    /// <see langword="null"/> when the answer is not a success or says something else.
    /// </returns>
    public static bool? PrivacyEnabled(OpenSrsReply reply)
    {
        if (!reply.IsOk)
        {
            return null;
        }

        return reply.Attributes.Text(OpenSrsKeys.State) switch
        {
            OpenSrsTokens.PrivacyEnabled or OpenSrsTokens.PrivacyEnabling => true,
            OpenSrsTokens.PrivacyDisabled or OpenSrsTokens.PrivacyDisabling => false,
            _ => null,
        };
    }

    /// <summary>Reads whether the orders of a domain include one of the given kinds that still waits.</summary>
    /// <param name="reply">The answer to the list of orders.</param>
    /// <param name="name">The domain the orders were asked for; an order of another domain does not count.</param>
    /// <param name="types">The kinds of order that count, as OpenSRS names them.</param>
    /// <returns>
    /// <see langword="true"/> when an order of one of the kinds waits for the domain, <see langword="false"/> when none
    /// does and <see langword="null"/> when the answer is not a success or a waiting order does not say its kind or its
    /// domain, so the plugin cannot tell whether it is the one asked about.
    /// </returns>
    public static bool? HasPendingOrder(OpenSrsReply reply, OpenSrsDomainName name, IReadOnlyCollection<string> types)
    {
        if (!reply.IsOk)
        {
            return null;
        }

        var unreadable = false;
        var orders = reply.Attributes.List(OpenSrsKeys.Orders)?.Items.OfType<OpenSrsAssoc>() ?? [];
        foreach (var order in orders)
        {
            if (order.Text(OpenSrsKeys.Status) is not { } status || !PendingOrderStatuses.Contains(status))
            {
                continue;
            }

            if (order.Text(OpenSrsKeys.Type) is not { } type || order.Text(OpenSrsKeys.Domain) is not { } domain)
            {
                unreadable = true;
            }
            else if (types.Contains(type) && string.Equals(domain, name.Value, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return unreadable ? null : false;
    }

    /// <summary>Reads one page of the listing of domains by expiry date.</summary>
    /// <param name="reply">The answer to the listing.</param>
    /// <returns>
    /// The page, or <see langword="null"/> when the answer is not a success or does not hold the items the plugin needs,
    /// so a domain is never dropped from a page the plugin could not read.
    /// </returns>
    public static OpenSrsListedPage? ExpiringDomains(OpenSrsReply reply)
    {
        if (!reply.IsOk || reply.Attributes.Text(OpenSrsKeys.Remainder) is not { } remainder
            || remainder is not (OpenSrsKeys.FlagOn or OpenSrsKeys.FlagOff))
        {
            return null;
        }

        var domains = new List<OpenSrsListedDomain>();
        var listed = reply.Attributes.List(OpenSrsKeys.ExpiringDomains);
        if (listed is null && reply.Attributes.Get(OpenSrsKeys.ExpiringDomains) is not null)
        {
            return null;
        }

        foreach (var item in listed?.Items ?? [])
        {
            if (item is not OpenSrsAssoc entry
                || entry.Text(OpenSrsKeys.ListedName) is not { } text
                || OpenSrsDomainName.Parse(text) is not { } name
                || !DateOnly.TryParseExact(
                    entry.Text(OpenSrsKeys.ListedExpireDate),
                    OpenSrsDates.DayFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var expires))
            {
                return null;
            }

            domains.Add(new OpenSrsListedDomain(name, expires));
        }

        return new OpenSrsListedPage(domains, remainder == OpenSrsKeys.FlagOn);
    }

    /// <summary>Reads the names a suggestion offers as available.</summary>
    /// <param name="reply">The answer to the request for suggestions.</param>
    /// <returns>
    /// The available names in the order of the answer, without a repeat, or <see langword="null"/> when the answer is not
    /// a success or a name in it cannot be read. A name that is not available is left out.
    /// </returns>
    public static IReadOnlyList<OpenSrsDomainName>? Suggestions(OpenSrsReply reply)
    {
        if (!reply.IsOk)
        {
            return null;
        }

        var names = new List<OpenSrsDomainName>();
        var items = reply.Attributes.Assoc(OpenSrsKeys.ServiceSuggestion)?.List(OpenSrsKeys.Items)?.Items ?? [];
        foreach (var item in items)
        {
            if (item is not OpenSrsAssoc entry
                || entry.Text(OpenSrsKeys.Domain) is not { } text
                || entry.Text(OpenSrsKeys.Status) is not { } status
                || OpenSrsDomainName.Parse(text) is not { } name)
            {
                return null;
            }

            if (status == OpenSrsTokens.Available && names.All(known => known.Value != name.Value))
            {
                names.Add(name);
            }
        }

        return names;
    }
}

using System.Globalization;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// Builds the commands the plugin sends to OpenSRS. It holds no logic of the plugin: it only names things the way
/// OpenSRS expects.
/// </summary>
internal static class OpenSrsCommands
{
    /// <summary>Builds the lookup of a domain name.</summary>
    /// <param name="domain">The name.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand Lookup(OpenSrsDomainName domain)
    {
        return new OpenSrsCommand(OpenSrsAction.Lookup, OpenSrsObject.Domain, OnDomain(domain));
    }

    /// <summary>Builds the read of one kind of data of a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="type">The kind of data.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand Get(OpenSrsDomainName domain, OpenSrsGetType type)
    {
        return new OpenSrsCommand(
            OpenSrsAction.Get,
            OpenSrsObject.Domain,
            OnDomain(domain).With(OpenSrsKeys.Type, OpenSrsWireNames.For(type)));
    }

    /// <summary>Builds the order of a new registration, carried out at once.</summary>
    /// <param name="domain">The name to register.</param>
    /// <param name="years">The registration period in years.</param>
    /// <param name="whoisPrivacy">Whether WHOIS privacy starts with the registration.</param>
    /// <param name="autoRenew">Whether OpenSRS renews the domain by itself.</param>
    /// <param name="nameservers">
    /// The nameservers to delegate to, in order, or an empty list for the reseller's own.
    /// </param>
    /// <param name="contacts">The contacts of the domain by role, in the form of OpenSRS.</param>
    /// <param name="username">The user name of the registrant profile the order creates.</param>
    /// <param name="password">The password of the registrant profile the order creates. Secret.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand Register(
        OpenSrsDomainName domain,
        int years,
        bool whoisPrivacy,
        bool autoRenew,
        IReadOnlyList<string> nameservers,
        OpenSrsContactSet contacts,
        string username,
        string password)
    {
        var attributes = OnDomain(domain)
            .With(OpenSrsKeys.RegType, OpenSrsKeys.RegTypeNew)
            .With(OpenSrsKeys.RegUsername, username)
            .With(OpenSrsKeys.RegPassword, password)
            .With(OpenSrsKeys.Period, Number(years))
            .With(OpenSrsKeys.Handle, OpenSrsKeys.HandleProcess)
            .With(OpenSrsKeys.AutoRenew, OpenSrsScalar.Flag(autoRenew))
            .With(OpenSrsKeys.WhoisPrivacyFlag, OpenSrsScalar.Flag(whoisPrivacy))
            .With(OpenSrsKeys.CustomTechContact, OpenSrsScalar.Flag(contacts.Tech is not null))
            .With(OpenSrsKeys.CustomNameservers, OpenSrsScalar.Flag(nameservers.Count > 0))
            .With(OpenSrsKeys.ContactSet, ContactSetOf(contacts));
        if (nameservers.Count > 0)
        {
            attributes = attributes.With(OpenSrsKeys.NameserverList, NameserverArray(nameservers));
        }

        return new OpenSrsCommand(OpenSrsAction.SwRegister, OpenSrsObject.Domain, attributes);
    }

    /// <summary>Builds the order of a transfer in, carried out at once.</summary>
    /// <param name="domain">The name to transfer in.</param>
    /// <param name="authCode">The authorization code from the current registrar. Secret.</param>
    /// <param name="whoisPrivacy">Whether WHOIS privacy starts with the transfer.</param>
    /// <param name="contacts">The contacts of the domain by role, in the form of OpenSRS.</param>
    /// <param name="username">The user name of the registrant profile the order creates.</param>
    /// <param name="password">The password of the registrant profile the order creates. Secret.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand Transfer(
        OpenSrsDomainName domain,
        string authCode,
        bool whoisPrivacy,
        OpenSrsContactSet contacts,
        string username,
        string password)
    {
        var attributes = OnDomain(domain)
            .With(OpenSrsKeys.RegType, OpenSrsKeys.RegTypeTransfer)
            .With(OpenSrsKeys.RegUsername, username)
            .With(OpenSrsKeys.RegPassword, password)
            .With(OpenSrsKeys.AuthInfo, authCode)
            .With(OpenSrsKeys.Handle, OpenSrsKeys.HandleProcess)
            .With(OpenSrsKeys.WhoisPrivacyFlag, OpenSrsScalar.Flag(whoisPrivacy))
            .With(OpenSrsKeys.CustomTechContact, OpenSrsScalar.Flag(contacts.Tech is not null))
            .With(OpenSrsKeys.CustomTransferNameservers, OpenSrsScalar.Flag(false))
            .With(OpenSrsKeys.ChangeContact, OpenSrsScalar.Flag(true))
            .With(OpenSrsKeys.ContactSet, ContactSetOf(contacts));
        return new OpenSrsCommand(OpenSrsAction.SwRegister, OpenSrsObject.Domain, attributes);
    }

    /// <summary>Builds the renewal of a domain, carried out at once.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="years">The number of years to add.</param>
    /// <param name="autoRenew">The automatic renewal flag the domain keeps.</param>
    /// <param name="currentExpirationYear">The year the registry holds as the expiry of the domain.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand Renew(OpenSrsDomainName domain, int years, bool autoRenew, int currentExpirationYear)
    {
        var attributes = OnDomain(domain)
            .With(OpenSrsKeys.AutoRenew, OpenSrsScalar.Flag(autoRenew))
            .With(OpenSrsKeys.CurrentExpirationYear, Number(currentExpirationYear))
            .With(OpenSrsKeys.Handle, OpenSrsKeys.HandleProcess)
            .With(OpenSrsKeys.Period, Number(years));
        return new OpenSrsCommand(OpenSrsAction.Renew, OpenSrsObject.Domain, attributes);
    }

    /// <summary>Builds the check of a transfer in, which also reports the state of a transfer under way.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand CheckTransfer(OpenSrsDomainName domain)
    {
        return new OpenSrsCommand(
            OpenSrsAction.CheckTransfer,
            OpenSrsObject.Domain,
            OnDomain(domain).With(OpenSrsKeys.CheckStatus, OpenSrsScalar.Flag(true)));
    }

    /// <summary>Builds the cancel of a transfer in.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="reseller">The reseller user name.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand CancelTransfer(OpenSrsDomainName domain, string reseller)
    {
        return new OpenSrsCommand(
            OpenSrsAction.CancelTransfer,
            OpenSrsObject.Transfer,
            OnDomain(domain).With(OpenSrsKeys.Reseller, reseller));
    }

    /// <summary>Builds the change of the lock of a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="locked">Whether the domain is to be locked.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand SetLock(OpenSrsDomainName domain, bool locked)
    {
        return Modify(domain, OpenSrsModifyData.Status)
            .With(OpenSrsKeys.LockState, OpenSrsScalar.Flag(locked))
            .ToCommand();
    }

    /// <summary>Builds the change of the renewal flags of a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="autoRenew">Whether OpenSRS renews the domain by itself.</param>
    /// <param name="letExpire">Whether the domain expires silently at the end of its term.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand SetExpireAction(OpenSrsDomainName domain, bool autoRenew, bool letExpire)
    {
        return Modify(domain, OpenSrsModifyData.ExpireAction)
            .With(OpenSrsKeys.AutoRenew, OpenSrsScalar.Flag(autoRenew))
            .With(OpenSrsKeys.LetExpire, OpenSrsScalar.Flag(letExpire))
            .ToCommand();
    }

    /// <summary>Builds the change of the WHOIS privacy of a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="enabled">Whether WHOIS privacy is to be on.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand SetWhoisPrivacy(OpenSrsDomainName domain, bool enabled)
    {
        return Modify(domain, OpenSrsModifyData.WhoisPrivacyState)
            .With(OpenSrsKeys.State, enabled ? OpenSrsTokens.PrivacyEnable : OpenSrsTokens.PrivacyDisable)
            .ToCommand();
    }

    /// <summary>
    /// Builds the change of the contacts of a domain: the owner, the administrative and billing contacts, and the
    /// technical contact when there is one.
    /// </summary>
    /// <param name="domain">The domain.</param>
    /// <param name="contacts">The contacts by role, in the form of OpenSRS.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand SetContact(OpenSrsDomainName domain, OpenSrsContactSet contacts)
    {
        return Modify(domain, OpenSrsModifyData.ContactInfo)
            .With(OpenSrsKeys.ContactSet, ContactSetOf(contacts))
            .ToCommand();
    }

    /// <summary>Builds the replacement of the nameservers of a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="nameservers">The complete list, in order.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand AssignNameservers(OpenSrsDomainName domain, IReadOnlyList<string> nameservers)
    {
        var assigned = new OpenSrsList(nameservers.Select(name => (OpenSrsValue)new OpenSrsScalar(name)).ToList());
        var attributes = OnDomain(domain)
            .With(OpenSrsKeys.OperationType, OpenSrsKeys.OperationAssign)
            .With(OpenSrsKeys.AssignNameservers, assigned);
        return new OpenSrsCommand(OpenSrsAction.AdvancedUpdateNameservers, OpenSrsObject.Domain, attributes);
    }

    /// <summary>Builds the read of the balance of the reseller account, which changes nothing.</summary>
    /// <returns>The command.</returns>
    public static OpenSrsCommand Balance()
    {
        return new OpenSrsCommand(OpenSrsAction.GetBalance, OpenSrsObject.Domain, null);
    }

    /// <summary>Builds the list of the orders placed for a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand OrdersByDomain(OpenSrsDomainName domain)
    {
        return new OpenSrsCommand(OpenSrsAction.GetOrdersByDomain, OpenSrsObject.Domain, OnDomain(domain));
    }

    /// <summary>Builds the read of the DNS zone of a domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand GetDnsZone(OpenSrsDomainName domain)
    {
        return new OpenSrsCommand(OpenSrsAction.GetDnsZone, OpenSrsObject.Domain, OnDomain(domain));
    }

    /// <summary>
    /// Builds the replacement of the DNS zone of a domain. OpenSRS replaces every record with the ones sent, so the
    /// caller sends the whole zone.
    /// </summary>
    /// <param name="domain">The domain.</param>
    /// <param name="records">The records of the whole zone, by type, as <see cref="OpenSrsDnsZone"/> writes them.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand SetDnsZone(OpenSrsDomainName domain, OpenSrsAssoc records)
    {
        return new OpenSrsCommand(
            OpenSrsAction.SetDnsZone,
            OpenSrsObject.Domain,
            OnDomain(domain).With(OpenSrsKeys.Records, records));
    }

    /// <summary>Builds the listing of the domains of the reseller whose registration ends within a range of dates.</summary>
    /// <param name="from">The first day of the range.</param>
    /// <param name="to">The last day of the range.</param>
    /// <param name="page">The number of the page wanted; the first page is 1.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand ExpiringDomains(DateOnly from, DateOnly to, int page)
    {
        var attributes = OpenSrsAssoc.Empty
            .With(OpenSrsKeys.ExpireFrom, Day(from))
            .With(OpenSrsKeys.ExpireTo, Day(to))
            .With(OpenSrsKeys.Page, Number(page));
        return new OpenSrsCommand(OpenSrsAction.GetDomainsByExpireDate, OpenSrsObject.Domain, attributes);
    }

    /// <summary>Builds the request for names similar to a search term.</summary>
    /// <param name="query">The search term, without a top level domain.</param>
    /// <param name="tlds">The top level domains to suggest, without a leading dot.</param>
    /// <param name="maximum">The most names to answer.</param>
    /// <returns>The command.</returns>
    public static OpenSrsCommand NameSuggest(string query, IReadOnlyList<string> tlds, int maximum)
    {
        var services = new OpenSrsList([new OpenSrsScalar(OpenSrsKeys.ServiceSuggestion)]);
        var dotted = new OpenSrsList(tlds.Select(tld => (OpenSrsValue)new OpenSrsScalar("." + tld)).ToList());
        var suggestion = OpenSrsAssoc.Empty.With(OpenSrsKeys.Maximum, Number(maximum));
        var attributes = OpenSrsAssoc.Empty
            .With(OpenSrsKeys.SearchString, query)
            .With(OpenSrsKeys.Services, services)
            .With(OpenSrsKeys.Tlds, dotted)
            .With(
                OpenSrsKeys.ServiceOverride,
                OpenSrsAssoc.Empty.With(OpenSrsKeys.ServiceSuggestion, suggestion));
        return new OpenSrsCommand(OpenSrsAction.NameSuggest, OpenSrsObject.Domain, attributes);
    }

    /// <summary>Starts the attributes of a command that acts on one domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The attributes holding the domain.</returns>
    private static OpenSrsAssoc OnDomain(OpenSrsDomainName domain)
    {
        return OpenSrsAssoc.Empty.With(OpenSrsKeys.Domain, domain.Value);
    }

    /// <summary>Starts a modification of one domain that affects that domain only.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="data">The kind of data the modification changes.</param>
    /// <returns>The attributes of the modification, to be completed and turned into a command.</returns>
    private static OpenSrsModification Modify(OpenSrsDomainName domain, OpenSrsModifyData data)
    {
        var attributes = OnDomain(domain)
            .With(OpenSrsKeys.Data, OpenSrsWireNames.For(data))
            .With(OpenSrsKeys.AffectDomains, OpenSrsScalar.Flag(false));
        return new OpenSrsModification(attributes);
    }

    /// <summary>Writes a number the way OpenSRS reads it.</summary>
    /// <param name="number">The number.</param>
    /// <returns>The scalar holding the number in invariant form.</returns>
    private static OpenSrsScalar Number(int number)
    {
        return new OpenSrsScalar(number.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Writes a day the way OpenSRS reads it, <c>yyyy-MM-dd</c>.</summary>
    /// <param name="day">The day.</param>
    /// <returns>The scalar holding the day in invariant form.</returns>
    private static OpenSrsScalar Day(DateOnly day)
    {
        return new OpenSrsScalar(day.ToString(OpenSrsDates.DayFormat, CultureInfo.InvariantCulture));
    }

    /// <summary>Makes the contact set of an order or of a contact change, one entry per role.</summary>
    /// <param name="contacts">The contacts by role.</param>
    /// <returns>The contact set, with the technical entry only when there is a technical contact.</returns>
    private static OpenSrsAssoc ContactSetOf(OpenSrsContactSet contacts)
    {
        var set = OpenSrsAssoc.Empty
            .With(OpenSrsKeys.ContactOwner, contacts.Owner)
            .With(OpenSrsKeys.ContactAdmin, contacts.Admin)
            .With(OpenSrsKeys.ContactBilling, contacts.Billing);
        return contacts.Tech is { } tech ? set.With(OpenSrsKeys.ContactTech, tech) : set;
    }

    /// <summary>Makes the list of nameservers of an order, each with its position.</summary>
    /// <param name="nameservers">The nameservers, in order.</param>
    /// <returns>The array of nameserver items.</returns>
    private static OpenSrsList NameserverArray(IReadOnlyList<string> nameservers)
    {
        var items = new List<OpenSrsValue>();
        for (var index = 0; index < nameservers.Count; index++)
        {
            items.Add(OpenSrsAssoc.Empty
                .With(OpenSrsKeys.NameserverName, nameservers[index])
                .With(OpenSrsKeys.NameserverSortOrder, Number(OpenSrsLimits.FirstSortOrder + index)));
        }

        return new OpenSrsList(items);
    }
}

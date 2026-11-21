using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>What the reseller holds about a domain, as the <c>all_info</c> answer reports it.</summary>
internal sealed class OpenSrsDomainInfo
{
    /// <summary>Initializes a new instance of the <see cref="OpenSrsDomainInfo"/> class.</summary>
    /// <param name="isSponsored">Whether the domain is held under the reseller profile.</param>
    /// <param name="expiresAt">
    /// When the registration ends, or <see langword="null"/> when the answer has no readable date.
    /// </param>
    /// <param name="autoRenew">The automatic renewal flag, or <see langword="null"/> when the answer has none.</param>
    /// <param name="letExpire">
    /// The flag that lets the domain expire silently, or <see langword="null"/> when the answer has none.
    /// </param>
    /// <param name="nameservers">The names of the nameservers, in their order.</param>
    /// <param name="owner">
    /// The contact of the owner in the form of OpenSRS, or <see langword="null"/> when the answer has none.
    /// </param>
    /// <param name="admin">
    /// The administrative contact in the form of OpenSRS, or <see langword="null"/> when the answer has none.
    /// </param>
    /// <param name="billing">
    /// The billing contact in the form of OpenSRS, or <see langword="null"/> when the answer has none.
    /// </param>
    /// <param name="tech">
    /// The technical contact in the form of OpenSRS, or <see langword="null"/> when the answer has none.
    /// </param>
    public OpenSrsDomainInfo(
        bool isSponsored,
        DateTimeOffset? expiresAt,
        bool? autoRenew,
        bool? letExpire,
        IReadOnlyList<string> nameservers,
        OpenSrsAssoc? owner,
        OpenSrsAssoc? admin,
        OpenSrsAssoc? billing,
        OpenSrsAssoc? tech)
    {
        IsSponsored = isSponsored;
        ExpiresAt = expiresAt;
        AutoRenew = autoRenew;
        LetExpire = letExpire;
        Nameservers = nameservers;
        Owner = owner;
        Admin = admin;
        Billing = billing;
        Tech = tech;
    }

    /// <summary>
    /// Gets a value that says the domain is held under the reseller profile, not under another reseller.
    /// </summary>
    public bool IsSponsored { get; }

    /// <summary>
    /// Gets when the registration ends, or <see langword="null"/> when the answer has no readable date.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; }

    /// <summary>Gets the automatic renewal flag, or <see langword="null"/> when the answer has none.</summary>
    public bool? AutoRenew { get; }

    /// <summary>
    /// Gets the flag that lets the domain expire silently, or <see langword="null"/> when the answer has none.
    /// </summary>
    public bool? LetExpire { get; }

    /// <summary>Gets the names of the nameservers, lower case, in their order.</summary>
    public IReadOnlyList<string> Nameservers { get; }

    /// <summary>
    /// Gets the contact of the owner in the form of OpenSRS, or <see langword="null"/> when the answer has none.
    /// Personal data.
    /// </summary>
    public OpenSrsAssoc? Owner { get; }

    /// <summary>
    /// Gets the administrative contact in the form of OpenSRS, or <see langword="null"/> when the answer has none.
    /// Personal data.
    /// </summary>
    public OpenSrsAssoc? Admin { get; }

    /// <summary>
    /// Gets the billing contact in the form of OpenSRS, or <see langword="null"/> when the answer has none.
    /// Personal data.
    /// </summary>
    public OpenSrsAssoc? Billing { get; }

    /// <summary>
    /// Gets the technical contact in the form of OpenSRS, or <see langword="null"/> when the answer has none.
    /// Personal data.
    /// </summary>
    public OpenSrsAssoc? Tech { get; }

    /// <summary>Reads the answer to an <c>all_info</c> query.</summary>
    /// <param name="reply">The successful answer.</param>
    /// <returns>
    /// What the answer reports, or <see langword="null"/> when it does not say whether the reseller holds the domain.
    /// </returns>
    public static OpenSrsDomainInfo? From(OpenSrsReply reply)
    {
        var attributes = reply.Attributes;
        var sponsored = OpenSrsFlags.Read(attributes.Text(OpenSrsKeys.SponsoringReseller));
        if (sponsored is null)
        {
            return null;
        }

        var contactSet = attributes.Assoc(OpenSrsKeys.ContactSet);
        return new OpenSrsDomainInfo(
            sponsored.Value,
            OpenSrsDates.Parse(attributes.Text(OpenSrsKeys.ExpireDate)),
            OpenSrsFlags.Read(attributes.Text(OpenSrsKeys.AutoRenew)),
            OpenSrsFlags.Read(attributes.Text(OpenSrsKeys.LetExpire)),
            NameserversOf(attributes.List(OpenSrsKeys.NameserverList)),
            contactSet?.Assoc(OpenSrsKeys.ContactOwner),
            contactSet?.Assoc(OpenSrsKeys.ContactAdmin),
            contactSet?.Assoc(OpenSrsKeys.ContactBilling),
            contactSet?.Assoc(OpenSrsKeys.ContactTech));
    }

    /// <summary>Prints the type only, because the contact is personal data.</summary>
    /// <returns>The type name.</returns>
    public override string ToString()
    {
        return nameof(OpenSrsDomainInfo);
    }

    /// <summary>Reads the nameserver names in the order OpenSRS gives them by position.</summary>
    /// <param name="list">The array of nameserver items, or <see langword="null"/> when the answer has none.</param>
    /// <returns>The names, lower case, ordered by position; an item without a name is left out.</returns>
    private static IReadOnlyList<string> NameserversOf(OpenSrsList? list)
    {
        if (list is null)
        {
            return [];
        }

        var entries = new List<(int Position, int Index, string Name)>();
        var index = 0;
        foreach (var item in list.Items)
        {
            if (item is OpenSrsAssoc entry && entry.Text(OpenSrsKeys.NameserverName) is { Length: > 0 } name)
            {
                var position = int.TryParse(entry.Text(OpenSrsKeys.NameserverSortOrderReply), out var parsed)
                    ? parsed
                    : int.MaxValue;
                entries.Add((position, index, OpenSrsNameservers.Normalize(name)));
            }

            index++;
        }

        return entries
            .OrderBy(entry => entry.Position)
            .ThenBy(entry => entry.Index)
            .Select(entry => entry.Name)
            .ToList();
    }
}

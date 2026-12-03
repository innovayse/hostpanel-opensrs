namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>
/// The commands of the OpenSRS XML API that this plugin sends. The values start at 1 and 0 is not valid.
/// </summary>
internal enum OpenSrsAction
{
    /// <summary>Asks whether a domain name can be registered.</summary>
    Lookup = 1,

    /// <summary>Registers a domain or starts a transfer in, depending on the registration type.</summary>
    SwRegister = 2,

    /// <summary>Renews a domain for more years.</summary>
    Renew = 3,

    /// <summary>Reads one kind of data about a domain.</summary>
    Get = 4,

    /// <summary>Changes one kind of data of a domain.</summary>
    Modify = 5,

    /// <summary>Reads whether a domain can be transferred in, or how a transfer in stands.</summary>
    CheckTransfer = 6,

    /// <summary>Cancels a transfer in that waits for the approval of the owner.</summary>
    CancelTransfer = 7,

    /// <summary>Reads the balance of the reseller account.</summary>
    GetBalance = 8,

    /// <summary>Adds, removes or replaces the nameservers of a domain.</summary>
    AdvancedUpdateNameservers = 9,

    /// <summary>Lists the orders placed for a domain.</summary>
    GetOrdersByDomain = 10,

    /// <summary>Reads the records of the DNS zone OpenSRS hosts for a domain.</summary>
    GetDnsZone = 11,

    /// <summary>Replaces the records of the DNS zone OpenSRS hosts for a domain.</summary>
    SetDnsZone = 12,

    /// <summary>Lists the domains of the reseller whose registration ends within a range of dates.</summary>
    GetDomainsByExpireDate = 13,

    /// <summary>Suggests domain names for a search term.</summary>
    NameSuggest = 14,
}

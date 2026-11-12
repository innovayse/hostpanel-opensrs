namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>What a lookup of a domain name answered. The values start at 1 and 0 is not valid.</summary>
internal enum OpenSrsLookupOutcome
{
    /// <summary>The domain can be registered.</summary>
    Available = 1,

    /// <summary>The domain is taken.</summary>
    Taken = 2,

    /// <summary>
    /// The domain is a registry premium name, which the plugin does not register because it cannot confirm the price.
    /// </summary>
    Premium = 3,

    /// <summary>The domain is taken by a registration that waits at an asynchronous registry.</summary>
    WaitingRegistration = 4,

    /// <summary>OpenSRS does not service the top level domain.</summary>
    NotServiced = 5,

    /// <summary>The answer is none of the above and the plugin cannot tell what it means.</summary>
    Undecided = 6,
}

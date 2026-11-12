namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>The kind of data a <c>get</c> command reads. The values start at 1 and 0 is not valid.</summary>
internal enum OpenSrsGetType
{
    /// <summary>
    /// Everything the reseller holds about the domain: expiry, renewal flags, nameservers and contacts.
    /// </summary>
    AllInfo = 1,

    /// <summary>The authorization code that lets another registrar take the domain over.</summary>
    DomainAuthInfo = 2,

    /// <summary>The lock state of the domain.</summary>
    Status = 3,

    /// <summary>The state of the WHOIS privacy service of the domain.</summary>
    WhoisPrivacyState = 4,
}

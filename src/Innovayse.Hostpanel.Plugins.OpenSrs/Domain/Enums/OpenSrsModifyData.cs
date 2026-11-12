namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>The kind of data a <c>modify</c> command changes. The values start at 1 and 0 is not valid.</summary>
internal enum OpenSrsModifyData
{
    /// <summary>The contacts of the domain.</summary>
    ContactInfo = 1,

    /// <summary>The renewal flags of the domain.</summary>
    ExpireAction = 2,

    /// <summary>The lock state of the domain.</summary>
    Status = 3,

    /// <summary>The state of the WHOIS privacy service of the domain.</summary>
    WhoisPrivacyState = 4,
}

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>
/// The kind of command a refusal answers. The same response code means different things for different commands, so the
/// plugin picks the reason for a code only together with the scope. The values start at 1 and 0 is not valid.
/// </summary>
internal enum OpenSrsRefusalScope
{
    /// <summary>A new registration.</summary>
    Register = 1,

    /// <summary>A transfer in.</summary>
    Transfer = 2,

    /// <summary>A renewal.</summary>
    Renew = 3,

    /// <summary>A change of the contact.</summary>
    Contact = 4,

    /// <summary>A change of the nameservers.</summary>
    Nameservers = 5,
}

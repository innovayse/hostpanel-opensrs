namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>The object a command of the OpenSRS XML API acts on. The values start at 1 and 0 is not valid.</summary>
internal enum OpenSrsObject
{
    /// <summary>A domain, or the reseller account for the balance.</summary>
    Domain = 1,

    /// <summary>A transfer in.</summary>
    Transfer = 2,
}

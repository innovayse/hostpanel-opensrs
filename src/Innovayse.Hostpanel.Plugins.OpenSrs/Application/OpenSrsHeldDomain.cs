using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// A domain the reseller holds, with the connection that reached it and what OpenSRS reports about it.
/// </summary>
internal sealed class OpenSrsHeldDomain
{
    /// <summary>Initializes a new instance of the <see cref="OpenSrsHeldDomain"/> class.</summary>
    /// <param name="connection">The connection the domain was found on.</param>
    /// <param name="name">The name of the domain.</param>
    /// <param name="info">What OpenSRS reports about the domain.</param>
    public OpenSrsHeldDomain(OpenSrsConnection connection, OpenSrsDomainName name, OpenSrsDomainInfo info)
    {
        Connection = connection;
        Name = name;
        Info = info;
    }

    /// <summary>Gets the connection the domain was found on. Holds the key, which it never prints.</summary>
    public OpenSrsConnection Connection { get; }

    /// <summary>Gets the name of the domain.</summary>
    public OpenSrsDomainName Name { get; }

    /// <summary>Gets what OpenSRS reports about the domain.</summary>
    public OpenSrsDomainInfo Info { get; }

    /// <summary>Prints the type only: the domain can be personal data.</summary>
    /// <returns>The type name.</returns>
    public override string ToString()
    {
        return nameof(OpenSrsHeldDomain);
    }
}

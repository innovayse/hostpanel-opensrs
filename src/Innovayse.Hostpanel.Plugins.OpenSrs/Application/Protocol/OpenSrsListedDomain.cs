using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>One domain of the listing by expiry date.</summary>
/// <param name="Name">The domain.</param>
/// <param name="ExpiresOn">The day the registration ends; OpenSRS states no time zone.</param>
internal sealed record OpenSrsListedDomain(OpenSrsDomainName Name, DateOnly ExpiresOn);

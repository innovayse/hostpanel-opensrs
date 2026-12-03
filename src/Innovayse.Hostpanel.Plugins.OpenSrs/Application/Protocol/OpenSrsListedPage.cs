namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>One page of the listing of domains by expiry date.</summary>
/// <param name="Domains">The domains of the page.</param>
/// <param name="HasMore">Whether OpenSRS says more pages follow.</param>
internal sealed record OpenSrsListedPage(IReadOnlyList<OpenSrsListedDomain> Domains, bool HasMore);

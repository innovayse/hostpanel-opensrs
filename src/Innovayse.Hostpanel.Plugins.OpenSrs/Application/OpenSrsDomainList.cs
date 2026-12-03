using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// Lists the domains the reseller holds, for an import. OpenSRS has no plain list of domains: the listing it offers is
/// by expiry date, so the plugin asks for every date a registration held now can end on. The cursor is the number of the
/// page, which the host sends back unchanged.
/// </summary>
internal sealed class OpenSrsDomainList
{
    /// <summary>The first page of a listing.</summary>
    private const int FirstPage = 1;

    /// <summary>
    /// How far back the listing reaches, in days: a domain that has expired is held until the registry deletes it, which
    /// takes less than this.
    /// </summary>
    private const int LookBackDays = 400;

    /// <summary>The port to OpenSRS.</summary>
    private readonly IOpenSrsApi _api;

    /// <summary>The clock that says which dates a registration held now can end on.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsDomainList"/> class.</summary>
    /// <param name="api">The port to OpenSRS.</param>
    /// <param name="time">The clock that bounds the range of expiry dates.</param>
    public OpenSrsDomainList(IOpenSrsApi api, TimeProvider time)
    {
        _api = api;
        _time = time;
    }

    /// <summary>Reads one page of the domains the reseller holds.</summary>
    /// <param name="context">The account and the cursor of the page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, or a refusal.</returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public async Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        if (OpenSrsConnections.From(context.Connection) is not { } connection)
        {
            return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (!TryReadPage(context.Cursor, out var page))
        {
            return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        var command = OpenSrsCommands.ExpiringDomains(
            today.AddDays(-LookBackDays),
            today.AddYears(OpenSrsLimits.MaxYears).AddDays(1),
            page);
        var reply = await _api.SendAsync(connection, command, ct);
        var listed = OpenSrsReplyReader.ExpiringDomains(reply)
            ?? throw OpenSrsApiException.Undecided(OpenSrsAction.GetDomainsByExpireDate, reply.ResponseCode);
        var domains = listed.Domains
            .Select(domain => new RegistrarListedDomain(
                new RegistrarDomain(domain.Name.Value, domain.Name.Value),
                new DateTimeOffset(domain.ExpiresOn.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)))
            .ToList();
        var next = listed.HasMore ? (page + 1).ToString(CultureInfo.InvariantCulture) : null;
        return ValueResult<RegistrarDomainPage, RegistrarRefusalReason>.Done(new RegistrarDomainPage(domains, next));
    }

    /// <summary>Reads the number of the page from a cursor.</summary>
    /// <param name="cursor">The cursor, or <see langword="null"/> for the first page.</param>
    /// <param name="page">The number of the page.</param>
    /// <returns><see langword="true"/> when the cursor is none or a page number this plugin wrote.</returns>
    private static bool TryReadPage(string? cursor, out int page)
    {
        page = FirstPage;
        return cursor is null
            || (int.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out page) && page >= FirstPage);
    }
}

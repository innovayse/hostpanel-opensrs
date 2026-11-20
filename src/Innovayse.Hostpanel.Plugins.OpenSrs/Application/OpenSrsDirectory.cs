using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>Finds out whether the reseller holds a domain, and what OpenSRS reports about it.</summary>
internal sealed class OpenSrsDirectory
{
    /// <summary>The port to OpenSRS.</summary>
    private readonly IOpenSrsApi _api;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsDirectory"/> class.</summary>
    /// <param name="api">The port to OpenSRS.</param>
    public OpenSrsDirectory(IOpenSrsApi api)
    {
        _api = api;
    }

    /// <summary>
    /// Reads everything about a domain. A domain is held only when OpenSRS says it is under the reseller profile. It is
    /// not held when OpenSRS says it is another reseller's, or answers with a code that means the domain does not exist
    /// for the reseller (480) or its top level domain is not serviced (701). Any other answer, 465 included, is not
    /// taken for "not held".
    /// </summary>
    /// <param name="connection">The account to ask as.</param>
    /// <param name="name">The domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What OpenSRS reports, or <see langword="null"/> when the reseller does not hold the domain.</returns>
    /// <exception cref="OpenSrsApiException">The answer is neither of the above.</exception>
    public async Task<OpenSrsDomainInfo?> FindAsync(
        OpenSrsConnection connection,
        OpenSrsDomainName name,
        CancellationToken ct)
    {
        var command = OpenSrsCommands.Get(name, OpenSrsGetType.AllInfo);
        var reply = await _api.SendAsync(connection, command, ct);
        if (reply.IsOk)
        {
            var info = OpenSrsDomainInfo.From(reply) ?? throw OpenSrsApiException.Incomplete(command.Action);
            return info.IsSponsored ? info : null;
        }

        if (!reply.IsSuccess && reply.IsAnyOf(OpenSrsResponseCode.ObjectMissing, OpenSrsResponseCode.TldNotServiced))
        {
            return null;
        }

        throw OpenSrsApiException.Undecided(command.Action, reply.ResponseCode);
    }
}

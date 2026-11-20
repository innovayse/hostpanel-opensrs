using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;

/// <summary>The one call the plugin makes to OpenSRS: send a command, get the answer.</summary>
internal interface IOpenSrsApi
{
    /// <summary>Sends a command as the reseller of the connection and reads the answer.</summary>
    /// <param name="connection">The account to send as and the address to send to.</param>
    /// <param name="command">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer of OpenSRS, whatever its response code; a failed authentication throws instead.</returns>
    /// <exception cref="OpenSrsApiException">
    /// OpenSRS could not be reached, answered an HTTP error or a document that is not of its protocol, or did not
    /// authenticate the reseller.
    /// </exception>
    Task<OpenSrsReply> SendAsync(OpenSrsConnection connection, OpenSrsCommand command, CancellationToken ct);
}

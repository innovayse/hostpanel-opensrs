using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Extensions;

/// <summary>Helpers on <see cref="IOpenSrsApi"/> that more than one operation needs.</summary>
internal static class OpenSrsApiExtensions
{
    /// <summary>Sends a command whose only acceptable answer is plain success.</summary>
    /// <param name="api">The port.</param>
    /// <param name="connection">The account to send as.</param>
    /// <param name="command">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The successful answer.</returns>
    /// <exception cref="OpenSrsApiException">
    /// Any answer other than success: the plugin does not know what it means.
    /// </exception>
    public static async Task<OpenSrsReply> SendExpectingSuccessAsync(
        this IOpenSrsApi api,
        OpenSrsConnection connection,
        OpenSrsCommand command,
        CancellationToken ct)
    {
        var reply = await api.SendAsync(connection, command, ct);
        if (!reply.IsOk)
        {
            throw OpenSrsApiException.Undecided(command.Action, reply.ResponseCode);
        }

        return reply;
    }
}

using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>Turns the account the host hands over into the connection the plugin sends commands on.</summary>
internal static class OpenSrsConnections
{
    /// <summary>
    /// Builds the connection. With no saved address the account reaches the live API, or the test API when it asks for
    /// the sandbox. A saved address is used only when it names an OpenSRS host, and a sandbox account never reaches the
    /// live host, even when the saved address names it.
    /// </summary>
    /// <param name="account">The account of the call.</param>
    /// <returns>
    /// The connection, or <see langword="null"/> when the account has no user name or key, a user name that cannot be
    /// the value of a header, or a saved address that is not an https address of an OpenSRS host the account may use.
    /// </returns>
    public static OpenSrsConnection? From(RegistrarConnection account)
    {
        var username = account.AccountName?.Trim();
        var key = account.ApiKey?.Trim();
        if (string.IsNullOrEmpty(username)
            || string.IsNullOrEmpty(key)
            || !OpenSrsCharacters.IsPrintableAscii(username))
        {
            return null;
        }

        var endpoint = EndpointOf(account);
        return endpoint is null ? null : new OpenSrsConnection(username, key, endpoint, account.TestMode);
    }

    /// <summary>Chooses the address of the API.</summary>
    /// <param name="account">The account of the call.</param>
    /// <returns>The address, or <see langword="null"/> when the saved address is not usable.</returns>
    private static Uri? EndpointOf(RegistrarConnection account)
    {
        if (string.IsNullOrWhiteSpace(account.ApiUrl))
        {
            return account.TestMode ? OpenSrsHosts.Test : OpenSrsHosts.Live;
        }

        if (!Uri.TryCreate(account.ApiUrl.Trim(), UriKind.Absolute, out var custom)
            || !OpenSrsHosts.Serves(custom, account.TestMode))
        {
            return null;
        }

        return custom;
    }
}

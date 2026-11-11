using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>Turns the account the host hands over into the connection the plugin sends commands on.</summary>
internal static class OpenSrsConnections
{
    /// <summary>
    /// Builds the connection. The address is the one the admin saved, or the live API, or the test API when the account
    /// asks for the sandbox. A sandbox account never reaches the live host, even when the saved address names it.
    /// </summary>
    /// <param name="account">The account of the call.</param>
    /// <returns>
    /// The connection, or <see langword="null"/> when the account has no
    /// user name or key or an address that is not an absolute https address.
    /// </returns>
    public static OpenSrsConnection? From(RegistrarConnection account)
    {
        var username = account.AccountName?.Trim();
        var key = account.ApiKey?.Trim();
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(key))
        {
            return null;
        }

        var endpoint = EndpointOf(account);
        return endpoint is null ? null : new OpenSrsConnection(username, key, endpoint);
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
            || custom.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        if (account.TestMode && string.Equals(custom.Host, OpenSrsHosts.Live.Host, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return custom;
    }
}

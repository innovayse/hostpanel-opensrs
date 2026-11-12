namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

/// <summary>The addresses of the OpenSRS XML API.</summary>
internal static class OpenSrsHosts
{
    /// <summary>The live API. It accepts calls only from an address the reseller has allowed.</summary>
    public static readonly Uri Live = new("https://rr-n1-tor.opensrs.net:55443/");

    /// <summary>The test API, the sandbox, which moves no money.</summary>
    public static readonly Uri Test = new("https://horizon.opensrs.net:55443/");

    /// <summary>
    /// Tells whether an address is an https address of a host of OpenSRS that an account may use, on the port of its
    /// API, with no user information, query or fragment. The commands carry the contacts of the customers and the
    /// authorization codes, and the signature header names the reseller, so they go to no other host or port and never
    /// in the clear. An account in test mode may reach the test API only, so it never moves real money.
    /// </summary>
    /// <param name="address">The address the admin saved, or the address an exchange ended at.</param>
    /// <param name="testMode">Whether the account asks for the sandbox.</param>
    /// <returns>
    /// <see langword="true"/> when the address is plain https and its host and port are those of the test API, or of
    /// the live API when the account is not in test mode.
    /// </returns>
    public static bool Serves(Uri address, bool testMode)
    {
        if (address.Scheme != Uri.UriSchemeHttps
            || address.UserInfo.Length > 0
            || address.Query.Length > 0
            || address.Fragment.Length > 0)
        {
            return false;
        }

        return IsApi(address, Test) || (!testMode && IsApi(address, Live));
    }

    /// <summary>Tells whether an address names the host and the port of an API.</summary>
    /// <param name="address">The address to check.</param>
    /// <param name="api">The API, the live or the test one.</param>
    /// <returns><see langword="true"/> when the host is the same, ignoring case, and so is the port.</returns>
    private static bool IsApi(Uri address, Uri api)
    {
        return string.Equals(address.Host, api.Host, StringComparison.OrdinalIgnoreCase) && address.Port == api.Port;
    }
}

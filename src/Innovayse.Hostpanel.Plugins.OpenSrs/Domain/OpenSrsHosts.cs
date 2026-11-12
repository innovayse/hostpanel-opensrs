namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

/// <summary>The addresses of the OpenSRS XML API.</summary>
internal static class OpenSrsHosts
{
    /// <summary>The live API. It accepts calls only from an address the reseller has allowed.</summary>
    public static readonly Uri Live = new("https://rr-n1-tor.opensrs.net:55443/");

    /// <summary>The test API, the sandbox, which moves no money.</summary>
    public static readonly Uri Test = new("https://horizon.opensrs.net:55443/");

    /// <summary>
    /// Tells whether an address is an https address of a host of OpenSRS that an account may use, with no user
    /// information, query or fragment. The commands carry the contacts of the customers and the authorization codes,
    /// and the signature header names the reseller, so they go to no other host and never in the clear. An account in
    /// test mode may reach the test API only, so it never moves real money.
    /// </summary>
    /// <param name="address">The address the admin saved, or the address an exchange ended at.</param>
    /// <param name="testMode">Whether the account asks for the sandbox.</param>
    /// <returns>
    /// <see langword="true"/> when the address is plain https and its host is the test API, or the live API when the
    /// account is not in test mode.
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

        return string.Equals(address.Host, Test.Host, StringComparison.OrdinalIgnoreCase)
            || (!testMode && string.Equals(address.Host, Live.Host, StringComparison.OrdinalIgnoreCase));
    }
}

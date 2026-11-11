namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

/// <summary>The addresses of the OpenSRS XML API.</summary>
internal static class OpenSrsHosts
{
    /// <summary>The live API. It accepts calls only from an address the reseller has allowed.</summary>
    public static readonly Uri Live = new("https://rr-n1-tor.opensrs.net:55443/");

    /// <summary>The test API, the sandbox, which moves no money.</summary>
    public static readonly Uri Test = new("https://horizon.opensrs.net:55443/");
}

using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Domain;

/// <summary>The addresses an account may reach.</summary>
public sealed class OpenSrsHostsTests
{
    /// <summary>
    /// The live and the test API are served, the live one only to an account that is not in test mode.
    /// </summary>
    [Fact]
    public void Serves_TheApis_AreServedByMode()
    {
        Assert.True(OpenSrsHosts.Serves(OpenSrsHosts.Live, false));
        Assert.False(OpenSrsHosts.Serves(OpenSrsHosts.Live, true));
        Assert.True(OpenSrsHosts.Serves(OpenSrsHosts.Test, true));
        Assert.True(OpenSrsHosts.Serves(OpenSrsHosts.Test, false));
    }

    /// <summary>
    /// An address in the clear, or with user information, a query or a fragment, is not served, whatever its host.
    /// </summary>
    /// <param name="address">The address.</param>
    [Theory]
    [InlineData("http://horizon.opensrs.net:55443/")]
    [InlineData("https://user@horizon.opensrs.net:55443/")]
    [InlineData("https://horizon.opensrs.net:55443/?a=b")]
    [InlineData("https://horizon.opensrs.net:55443/#a")]
    [InlineData("https://elsewhere.example.test/")]
    public void Serves_PlainOrForeignAddress_IsFalse(string address)
    {
        Assert.False(OpenSrsHosts.Serves(new Uri(address), false));
    }

    /// <summary>
    /// A host of OpenSRS on a port other than the one of its API is not served, so a redirect to the same host on
    /// another port is not taken for the API, whether the port is the default of https or not.
    /// </summary>
    /// <param name="address">The address.</param>
    [Theory]
    [InlineData("https://horizon.opensrs.net/")]
    [InlineData("https://horizon.opensrs.net:8443/")]
    [InlineData("https://rr-n1-tor.opensrs.net/")]
    [InlineData("https://rr-n1-tor.opensrs.net:8443/")]
    public void Serves_ApiHostOnAnotherPort_IsFalse(string address)
    {
        Assert.False(OpenSrsHosts.Serves(new Uri(address), false));
    }

    /// <summary>
    /// A host of OpenSRS is served on the port of its API, whatever the case of its name and the path.
    /// </summary>
    [Fact]
    public void Serves_ApiHostOnItsPort_IsTrueWhateverTheCaseAndPath()
    {
        Assert.True(OpenSrsHosts.Serves(new Uri("https://HORIZON.opensrs.net:55443/other"), true));
        Assert.True(OpenSrsHosts.Serves(new Uri("https://rr-n1-tor.opensrs.net:55443/other"), false));
    }
}

using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>Turning the account of a call into a connection: what is not configured is not sent anywhere.</summary>
public sealed class OpenSrsConnectionsTests
{
    /// <summary>Builds the account of a call.</summary>
    /// <param name="apiUrl">The saved address, or <see langword="null"/>.</param>
    /// <param name="testMode">Whether the account asks for the sandbox.</param>
    /// <returns>The account.</returns>
    private static RegistrarConnection Account(string? apiUrl, bool testMode)
    {
        return new RegistrarConnection("user", "key", apiUrl, null, testMode);
    }

    /// <summary>With no saved address the account reaches the live API, or the test API in test mode.</summary>
    [Fact]
    public void From_NoAddress_ChoosesLiveOrTest()
    {
        Assert.Equal(OpenSrsHosts.Live, OpenSrsConnections.From(Account(null, false))?.Endpoint);
        Assert.Equal(OpenSrsHosts.Test, OpenSrsConnections.From(Account(null, true))?.Endpoint);
    }

    /// <summary>A missing user name or key is not configured.</summary>
    /// <param name="user">The user name.</param>
    /// <param name="key">The key.</param>
    [Theory]
    [InlineData(null, "key")]
    [InlineData("user", null)]
    [InlineData("", "key")]
    [InlineData("user", "   ")]
    public void From_MissingCredentials_IsNull(string? user, string? key)
    {
        Assert.Null(OpenSrsConnections.From(new RegistrarConnection(user, key, null, null, false)));
    }

    /// <summary>A saved https address of an OpenSRS host on the port of its API is used, whatever the path.</summary>
    [Fact]
    public void From_SavedAddressOfAnOpenSrsHost_IsUsed()
    {
        Assert.Equal(
            new Uri("https://rr-n1-tor.opensrs.net:55443/other"),
            OpenSrsConnections.From(Account("https://rr-n1-tor.opensrs.net:55443/other", false))?.Endpoint);
        Assert.Equal(
            new Uri("https://HORIZON.opensrs.net:55443/"),
            OpenSrsConnections.From(Account("https://HORIZON.opensrs.net:55443/", true))?.Endpoint);
    }

    /// <summary>A saved address that is not https is not used.</summary>
    [Fact]
    public void From_SavedAddressThatIsNotHttps_IsNull()
    {
        Assert.Null(OpenSrsConnections.From(Account("http://horizon.opensrs.net:55443/", true)));
        Assert.Null(OpenSrsConnections.From(Account("not an address", true)));
    }

    /// <summary>
    /// A saved address of a host that is not OpenSRS is not used, so the commands, which carry contacts and
    /// authorization codes, are never sent there.
    /// </summary>
    /// <param name="apiUrl">The saved address.</param>
    /// <param name="testMode">Whether the account asks for the sandbox.</param>
    [Theory]
    [InlineData("https://proxy.example.test/", false)]
    [InlineData("https://proxy.example.test/", true)]
    [InlineData("https://horizon.opensrs.net.example.test/", true)]
    [InlineData("https://rr-n1-tor.opensrs.net@proxy.example.test/", false)]
    [InlineData("https://opensrs.net/", false)]
    [InlineData("https://horizon.opensrs.net:55443/?next=https://proxy.example.test/", true)]
    [InlineData("https://reseller:secret@horizon.opensrs.net:55443/", true)]
    [InlineData("https://horizon.opensrs.net:55443/#proxy", true)]
    [InlineData("https://horizon.opensrs.net/", true)]
    [InlineData("https://rr-n1-tor.opensrs.net:8443/", false)]
    public void From_SavedAddressOfAnotherHost_IsNull(string apiUrl, bool testMode)
    {
        Assert.Null(OpenSrsConnections.From(Account(apiUrl, testMode)));
    }

    /// <summary>
    /// An account that asks for the sandbox never reaches the live host, even when its saved address names it.
    /// </summary>
    [Fact]
    public void From_TestModeWithTheLiveAddress_IsNull()
    {
        Assert.Null(OpenSrsConnections.From(Account(OpenSrsHosts.Live.ToString(), true)));
    }

    /// <summary>
    /// A user name that cannot be the value of a header is not configured, so no command is built for it and the call
    /// ends as a refusal instead of a failure that repeats.
    /// </summary>
    /// <param name="user">The user name.</param>
    [Theory]
    [InlineData("user\r\nX-Other: 1")]
    [InlineData("us\ter")]
    [InlineData("us\u00e9r")]
    public void From_UserNameThatIsNotAHeaderValue_IsNull(string user)
    {
        Assert.Null(OpenSrsConnections.From(new RegistrarConnection(user, "key", null, null, false)));
    }

    /// <summary>
    /// The connection remembers whether the account is in test mode, to check where an answer came from.
    /// </summary>
    [Fact]
    public void From_TestMode_IsKept()
    {
        Assert.True(OpenSrsConnections.From(Account(null, true))?.TestMode);
        Assert.False(OpenSrsConnections.From(Account(null, false))?.TestMode);
    }

    /// <summary>Blanks around the user name and the key, as pasted into a form, are dropped.</summary>
    [Fact]
    public void From_Blanks_AreTrimmed()
    {
        var connection = OpenSrsConnections.From(new RegistrarConnection(" user ", " key\n", null, null, false));

        Assert.Equal("user", connection?.Username);
        Assert.Equal("key", connection?.Key);
    }
}

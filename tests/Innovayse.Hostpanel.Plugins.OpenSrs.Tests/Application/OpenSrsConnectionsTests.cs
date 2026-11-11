using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>Turning the account of a call into a connection: what is not configured is not sent anywhere.</summary>
public sealed class OpenSrsConnectionsTests
{
    /// <summary>With no saved address the account reaches the live API, or the test API in test mode.</summary>
    [Fact]
    public void From_NoAddress_ChoosesLiveOrTest()
    {
        Assert.Equal(
            OpenSrsHosts.Live,
            OpenSrsConnections.From(new RegistrarConnection("user", "key", null, null, false))?.Endpoint);
        Assert.Equal(
            OpenSrsHosts.Test,
            OpenSrsConnections.From(new RegistrarConnection("user", "key", null, null, true))?.Endpoint);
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

    /// <summary>A saved https address is used, and any other address is not.</summary>
    [Fact]
    public void From_SavedAddress_MustBeHttps()
    {
        Assert.Equal(
            new Uri("https://proxy.example.test/"),
            OpenSrsConnections.From(
                new RegistrarConnection("user", "key", "https://proxy.example.test/", null, false))?.Endpoint);
        Assert.Null(
            OpenSrsConnections.From(new RegistrarConnection("user", "key", "http://proxy.example.test/", null, false)));
        Assert.Null(OpenSrsConnections.From(new RegistrarConnection("user", "key", "not an address", null, false)));
    }

    /// <summary>
    /// An account that asks for the sandbox never reaches the live host, even when its saved address names it.
    /// </summary>
    [Fact]
    public void From_TestModeWithTheLiveAddress_IsNull()
    {
        Assert.Null(
            OpenSrsConnections.From(new RegistrarConnection("user", "key", OpenSrsHosts.Live.ToString(), null, true)));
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

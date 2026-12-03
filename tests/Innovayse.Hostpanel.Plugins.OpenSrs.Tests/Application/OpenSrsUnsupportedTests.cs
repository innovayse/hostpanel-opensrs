using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>What the plugin does not do, and says so instead of faking it.</summary>
public sealed class OpenSrsUnsupportedTests
{
    /// <summary>
    /// The plugin implements the operations contract, the domain list and the suggestions, and none of the other optional
    /// interfaces: OpenSRS has no command behind e-mail forwarding and WHOIS lookup, the DNS management switch and the
    /// child nameservers are left out until the answers of their commands for a repeat are checked on the test
    /// environment, and the balance names no currency.
    /// </summary>
    [Fact]
    public void Plugin_ByItsInterfaces_ImplementsTheOperationsContractAndTheListAndSuggestions()
    {
        Assert.True(typeof(IRegistrarOperationsPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.True(typeof(IRegistrarDomainListPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.True(typeof(IRegistrarSuggestionsPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.False(typeof(IRegistrarChildNameserversPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.False(typeof(IRegistrarBalancePlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.False(typeof(IRegistrarEmailForwardingPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.False(typeof(IRegistrarDnsManagementPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.False(typeof(IRegistrarWhoisPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
    }

    /// <summary>The price list answers not supported and asks OpenSRS nothing.</summary>
    [Fact]
    public async Task Pricing_Asked_IsNotSupportedWithoutACall()
    {
        var harness = OpenSrsHarness.WithHeldDomain();

        var result = await harness.Plugin.GetTldPricingAsync(
            new RegistrarPricingContext(OpenSrsHarness.Connection()),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The plugin id is the one the manifest declares and the host keys its settings by.</summary>
    [Fact]
    public void PluginId_Constant_IsOpenSrs()
    {
        Assert.Equal("opensrs", OpenSrsRegistrarPlugin.PluginId);
    }
}

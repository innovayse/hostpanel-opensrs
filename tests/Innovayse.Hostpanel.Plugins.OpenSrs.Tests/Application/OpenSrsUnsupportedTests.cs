using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>What the plugin does not do, and says so instead of faking it.</summary>
public sealed class OpenSrsUnsupportedTests
{
    /// <summary>
    /// The plugin implements the operations contract and none of the optional interfaces: OpenSRS has no command behind
    /// e-mail forwarding and WHOIS lookup, and the DNS management switch is left out until the answer of the zone
    /// commands for a domain without a zone is checked on the test environment.
    /// </summary>
    [Fact]
    public void Plugin_ByItsInterfaces_ImplementsOnlyTheOperationsContract()
    {
        Assert.True(typeof(IRegistrarOperationsPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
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

using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application;
using Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Application;

/// <summary>What the plugin does not do, and says so instead of faking it.</summary>
public sealed class OpenSrsUnsupportedTests
{
    /// <summary>
    /// The plugin implements the operations contract and none of the optional interfaces, because OpenSRS has no
    /// command behind them.
    /// </summary>
    [Fact]
    public void Plugin_ByItsInterfaces_ImplementsOnlyTheOperationsContract()
    {
        Assert.True(typeof(IRegistrarOperationsPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.False(typeof(IRegistrarEmailForwardingPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.False(typeof(IRegistrarDnsManagementPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
        Assert.False(typeof(IRegistrarWhoisPlugin).IsAssignableFrom(typeof(OpenSrsRegistrarPlugin)));
    }

    /// <summary>The DNS records and the price list answer not supported and ask OpenSRS nothing.</summary>
    [Fact]
    public async Task DnsRecordsAndPricing_Asked_AreNotSupportedWithoutACall()
    {
        var harness = OpenSrsHarness.WithHeldDomain();
        var connection = OpenSrsHarness.Connection();
        var domain = OpenSrsHarness.Domain();
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "@", "192.0.2.1", 300, null);

        var outcomes = new[]
        {
            (await harness.Plugin.GetDnsRecordsAsync(
                new RegistrarDomainContext(connection, domain),
                CancellationToken.None)).Outcome,
            (await harness.Plugin.AddDnsRecordAsync(
                new RegistrarDnsRecordContext(connection, domain, record),
                CancellationToken.None)).Outcome,
            (await harness.Plugin.UpdateDnsRecordAsync(
                new RegistrarDnsRecordUpdateContext(connection, domain, record, record with { Value = "192.0.2.2" }),
                CancellationToken.None)).Outcome,
            (await harness.Plugin.DeleteDnsRecordAsync(
                new RegistrarDnsRecordRemovalContext(connection, domain, record),
                CancellationToken.None)).Outcome,
            (await harness.Plugin.GetTldPricingAsync(
                new RegistrarPricingContext(connection),
                CancellationToken.None)).Outcome,
        };

        Assert.All(outcomes, outcome => Assert.Equal(PanelOperationOutcome.NotSupported, outcome));
        Assert.Empty(harness.Server.Requests);
    }

    /// <summary>The plugin id is the one the manifest declares and the host keys its settings by.</summary>
    [Fact]
    public void PluginId_Constant_IsOpenSrs()
    {
        Assert.Equal("opensrs", OpenSrsRegistrarPlugin.PluginId);
    }
}

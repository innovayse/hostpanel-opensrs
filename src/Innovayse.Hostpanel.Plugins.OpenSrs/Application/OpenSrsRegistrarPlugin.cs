using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// OpenSRS as a domain registrar plugin. This is the entry point named in <c>plugin.json</c>: it implements
/// <see cref="IRegistrarOperationsPlugin"/> over the OpenSRS XML API and is the one place that composes the
/// Infrastructure client, since the host builds the plugin from its configuration and the transport.
/// </summary>
/// <remarks>
/// <para>
/// <b>Reference.</b> OpenSRS addresses every domain by its name, so the reference the plugin gives the host is the
/// normalized name (lower case, ASCII).
/// </para>
/// <para>
/// <b>Fail closed.</b> A refusal is an outcome only when the response code, or a structured field, gives it a clear
/// meaning. Every other answer, every transient code and every transport failure throws, and the host retries, which is
/// safe because each operation reads what OpenSRS holds before it acts. An order that OpenSRS queued instead of
/// carrying out is never reported as done.
/// </para>
/// <para>
/// <b>Not implemented.</b> The DNS zone records and the price list answer
/// <see cref="PanelOperationOutcome.NotSupported"/>: OpenSRS keeps no TTL per record and has no list of prices per top
/// level domain, and its zone call replaces the whole zone, which the plugin does not do blind. E-mail forwarding, the
/// DNS management switch and the WHOIS lookup are separate optional interfaces that this plugin does not implement,
/// because the OpenSRS domain API has no command for the first and the last, and the switch needs the records.
/// </para>
/// </remarks>
public sealed class OpenSrsRegistrarPlugin : RegistrarProviderBase, IRegistrarOperationsPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "opensrs";

    /// <summary>The operations that place or follow an order.</summary>
    private readonly OpenSrsOrders _orders;

    /// <summary>The operations that change or read a setting of a domain.</summary>
    private readonly OpenSrsDomainSettings _settings;

    /// <summary>The operations on the contact of a domain.</summary>
    private readonly OpenSrsContacts _contacts;

    /// <summary>The connection test.</summary>
    private readonly OpenSrsConnectionTester _tester;

    /// <summary>Initializes the plugin; called by the plugin activator via ActivatorUtilities.</summary>
    /// <param name="configuration">
    /// Composed configuration carrying the integration settings; the account of a call arrives in the call, so the
    /// plugin reads none.
    /// </param>
    /// <param name="logger">Records failures by command and number, never by domain, contact or key.</param>
    /// <param name="transport">
    /// The host's door to the network; every request to OpenSRS is sent on a client it creates.
    /// </param>
    public OpenSrsRegistrarPlugin(
        IConfiguration configuration,
        ILogger<OpenSrsRegistrarPlugin> logger,
        IPanelTransport transport)
        : base(PluginId, configuration, logger)
    {
        IOpenSrsApi api = new OpenSrsApiClient(transport, new PluginHttp(TimeProvider.System), Logger);
        var directory = new OpenSrsDirectory(api);
        var gate = new OpenSrsDomainGate(directory);
        _orders = new OpenSrsOrders(api, directory);
        _settings = new OpenSrsDomainSettings(api, gate);
        _contacts = new OpenSrsContacts(api, gate);
        _tester = new OpenSrsConnectionTester(api, Logger);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _orders.CheckAvailabilityAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _orders.RegisterAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _orders.TransferAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _orders.RenewAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _orders.CheckDomainActiveAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> CancelTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _orders.CancelTransferAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _settings.InitiateOutgoingTransferAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _settings.GetEppCodeAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(
        RegistrarNameserversContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _settings.SetNameserversAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _settings.SetAutoRenewAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _settings.SetWhoisPrivacyAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _settings.SetRegistrarLockAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _contacts.GetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(
        RegistrarContactContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _contacts.SetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(
        RegistrarPricingContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarTestConnectionContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return _tester.TestAsync(context, ct);
    }
}

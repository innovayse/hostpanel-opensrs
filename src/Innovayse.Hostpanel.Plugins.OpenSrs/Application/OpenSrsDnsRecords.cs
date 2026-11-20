using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Extensions;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// The operations on the records of the DNS zone OpenSRS hosts for a domain the reseller holds. OpenSRS replaces the
/// whole zone on every write, so each change reads the zone first, changes it in memory and writes it back whole. A
/// change that finds the zone already in the wanted state writes nothing, so a repeat is
/// <see cref="PanelOperationOutcome.AlreadyApplied"/>. A zone that holds anything the plugin cannot represent is never
/// rewritten, because the write would delete it: the call throws instead.
/// </summary>
internal sealed class OpenSrsDnsRecords
{
    /// <summary>The port to OpenSRS.</summary>
    private readonly IOpenSrsApi _api;

    /// <summary>The door to a domain the reseller holds.</summary>
    private readonly OpenSrsDomainGate _gate;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsDnsRecords"/> class.</summary>
    /// <param name="api">The port to OpenSRS.</param>
    /// <param name="gate">The door to a domain the reseller holds.</param>
    public OpenSrsDnsRecords(IOpenSrsApi api, OpenSrsDomainGate gate)
    {
        _api = api;
        _gate = gate;
    }

    /// <summary>Reads the records of the zone of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The records, with a TTL of zero because OpenSRS keeps none per record.</returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _gate.ReadAsync(
            context.Connection,
            context.Domain,
            async held =>
            {
                var zone = await ReadZoneAsync(held, ct);
                return ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Done(zone.Records);
            },
            ct);
    }

    /// <summary>Adds a record to the zone of a domain.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already there, not supported for a record type OpenSRS does not keep, or a refusal for a record that
    /// cannot be written or for a domain that does not use the OpenSRS DNS service.
    /// </returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public Task<OperationResult<RegistrarRefusalReason>> AddAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        if (CheckWritable(context.Record) is { } unwritable)
        {
            return Task.FromResult(unwritable);
        }

        return ChangeZoneAsync(
            context.Connection,
            context.Domain,
            records => records.Any(existing => OpenSrsDnsZone.Matches(existing, context.Record))
                ? null
                : records.Append(context.Record).ToList(),
            ct);
    }

    /// <summary>Replaces a record of the zone of a domain with new content.</summary>
    /// <param name="context">The account, the domain, the record as it is and the content it should have.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already that content, not found when neither the old nor the new record is in the zone, not supported for a
    /// record type OpenSRS does not keep, or a refusal.
    /// </returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        if (CheckWritable(context.Updated) is { } unwritable)
        {
            return Task.FromResult(unwritable);
        }

        return ChangeZoneAsync(
            context.Connection,
            context.Domain,
            records => ReplaceRecord(records, context.Current, context.Updated),
            ct,
            missingIsNotFound: records => !records.Any(existing => OpenSrsDnsZone.Matches(existing, context.Updated)));
    }

    /// <summary>Removes a record from the zone of a domain.</summary>
    /// <param name="context">The account, the domain and the record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, already gone, not supported for a record type OpenSRS does not keep, or a refusal.</returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        if (!OpenSrsDnsZone.IsSupported(context.Record.Type))
        {
            return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
        }

        return ChangeZoneAsync(
            context.Connection,
            context.Domain,
            records => records.Any(existing => OpenSrsDnsZone.Matches(existing, context.Record))
                ? records.Where(existing => !OpenSrsDnsZone.Matches(existing, context.Record)).ToList()
                : null,
            ct);
    }

    /// <summary>Answers for a record that cannot be written, before anything is asked.</summary>
    /// <param name="record">The record to write.</param>
    /// <returns>
    /// Not supported for a type OpenSRS does not keep, a refusal for a record that does not fit its type, and
    /// <see langword="null"/> for a record that can be written.
    /// </returns>
    private static OperationResult<RegistrarRefusalReason>? CheckWritable(RegistrarDnsRecord record)
    {
        if (!OpenSrsDnsZone.IsSupported(record.Type))
        {
            return OperationResult<RegistrarRefusalReason>.NotSupported();
        }

        return OpenSrsDnsZone.IsWritable(record)
            ? null
            : OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
    }

    /// <summary>Builds the zone with one record replaced.</summary>
    /// <param name="records">The records of the zone now.</param>
    /// <param name="current">The record to replace.</param>
    /// <param name="updated">The content it should have.</param>
    /// <returns>
    /// The records after the change, or <see langword="null"/> when there is nothing to write: the new content is
    /// already there, or the old record is not.
    /// </returns>
    private static List<RegistrarDnsRecord>? ReplaceRecord(
        IReadOnlyList<RegistrarDnsRecord> records,
        RegistrarDnsRecord current,
        RegistrarDnsRecord updated)
    {
        if (records.Any(existing => OpenSrsDnsZone.Matches(existing, updated))
            || !records.Any(existing => OpenSrsDnsZone.Matches(existing, current)))
        {
            return null;
        }

        return records
            .Select(existing => OpenSrsDnsZone.Matches(existing, current) ? updated : existing)
            .ToList();
    }

    /// <summary>Reads the zone of a held domain.</summary>
    /// <param name="held">The domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The zone.</returns>
    /// <exception cref="OpenSrsApiException">The answer is not a success, or is not a zone the plugin represents.</exception>
    private async Task<OpenSrsDnsZone> ReadZoneAsync(OpenSrsHeldDomain held, CancellationToken ct)
    {
        var reply = await _api.SendExpectingSuccessAsync(held.Connection, OpenSrsCommands.GetDnsZone(held.Name), ct);
        return OpenSrsDnsZone.From(reply) ?? throw OpenSrsApiException.Incomplete(OpenSrsAction.GetDnsZone);
    }

    /// <summary>Reads the zone, asks for the records it should have and writes them when they differ.</summary>
    /// <param name="connection">The account of the call.</param>
    /// <param name="domain">The domain of the call.</param>
    /// <param name="change">
    /// Builds the records the zone should have from the ones it has, or answers <see langword="null"/> when the zone is
    /// already as wanted.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="missingIsNotFound">
    /// For a change that names a record that must exist: tells, for a zone that needs no write, whether the record the
    /// call is about is missing, which is not found and not already done. <see langword="null"/> for a change where a
    /// zone that needs no write is already done.
    /// </param>
    /// <returns>The outcome of the change.</returns>
    /// <exception cref="OpenSrsApiException">An answer cannot be read or classified.</exception>
    private Task<OperationResult<RegistrarRefusalReason>> ChangeZoneAsync(
        RegistrarConnection connection,
        RegistrarDomain domain,
        Func<IReadOnlyList<RegistrarDnsRecord>, List<RegistrarDnsRecord>?> change,
        CancellationToken ct,
        Func<IReadOnlyList<RegistrarDnsRecord>, bool>? missingIsNotFound = null)
    {
        return _gate.ChangeAsync(
            connection,
            domain,
            async held =>
            {
                var zone = await ReadZoneAsync(held, ct);
                if (change(zone.Records) is not { } wanted)
                {
                    return missingIsNotFound?.Invoke(zone.Records) == true
                        ? OperationResult<RegistrarRefusalReason>.NotFound()
                        : OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                if (!zone.ServedByOpenSrs)
                {
                    // A zone the domain does not use would take the change and show nothing of it, so it is no success.
                    return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
                }

                var attribute = OpenSrsDnsZone.ToAttribute(wanted)
                    ?? throw OpenSrsApiException.Incomplete(OpenSrsAction.SetDnsZone);
                await _api.SendExpectingSuccessAsync(held.Connection, OpenSrsCommands.SetDnsZone(held.Name, attribute), ct);
                return OperationResult<RegistrarRefusalReason>.Done();
            },
            ct);
    }
}

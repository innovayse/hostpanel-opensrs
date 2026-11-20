using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Extensions;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// The operations that change or read a setting of a domain the reseller holds: nameservers, automatic renewal, WHOIS
/// privacy, the lock, the preparation of an outgoing transfer and the authorization code. Each reads the state first
/// and writes only when it differs, so a repeat is <see cref="PanelOperationOutcome.AlreadyApplied"/>.
/// </summary>
internal sealed class OpenSrsDomainSettings
{
    /// <summary>The port to OpenSRS.</summary>
    private readonly IOpenSrsApi _api;

    /// <summary>The door to a domain the reseller holds.</summary>
    private readonly OpenSrsDomainGate _gate;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsDomainSettings"/> class.</summary>
    /// <param name="api">The port to OpenSRS.</param>
    /// <param name="gate">The door to a domain the reseller holds.</param>
    public OpenSrsDomainSettings(IOpenSrsApi api, OpenSrsDomainGate gate)
    {
        _api = api;
        _gate = gate;
    }

    /// <summary>Replaces the nameservers of a domain.</summary>
    /// <param name="context">The account, the domain and the complete list.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, already that list, or a refusal.</returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(
        RegistrarNameserversContext context,
        CancellationToken ct)
    {
        return _gate.ChangeAsync(
            context.Connection,
            context.Domain,
            async held =>
            {
                if (OpenSrsNameservers.Wanted(context.Nameservers) is not { Count: > 0 } wanted)
                {
                    return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.NameserverInvalid);
                }

                if (held.Info.Nameservers.SequenceEqual(wanted, StringComparer.Ordinal))
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                await _api.SendExpectingSuccessAsync(
                    held.Connection,
                    OpenSrsCommands.AssignNameservers(held.Name, wanted),
                    ct);
                return OperationResult<RegistrarRefusalReason>.Done();
            },
            ct);
    }

    /// <summary>Switches the automatic renewal of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, or already in that state.</returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _gate.ChangeAsync(
            context.Connection,
            context.Domain,
            async held =>
            {
                if (held.Info.AutoRenew is not { } current || held.Info.LetExpire is not { } letExpire)
                {
                    throw OpenSrsApiException.Incomplete(OpenSrsAction.Get);
                }

                if (current == context.Enabled)
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                // Letting a domain expire silently contradicts renewing it, so switching renewal on clears that flag.
                var command = OpenSrsCommands.SetExpireAction(
                    held.Name,
                    context.Enabled,
                    !context.Enabled && letExpire);
                var reply = await _api.SendAsync(held.Connection, command, ct);
                if (reply.IsOk)
                {
                    return OperationResult<RegistrarRefusalReason>.Done();
                }

                if (reply.Is(OpenSrsResponseCode.NothingToDo))
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                throw OpenSrsApiException.Undecided(OpenSrsAction.Modify, reply.ResponseCode);
            },
            ct);
    }

    /// <summary>Switches the WHOIS privacy of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, or already in that state (also while OpenSRS is switching to it).</returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _gate.ChangeAsync(
            context.Connection,
            context.Domain,
            async held =>
            {
                var stateReply = await _api.SendAsync(
                    held.Connection,
                    OpenSrsCommands.Get(held.Name, OpenSrsGetType.WhoisPrivacyState),
                    ct);
                var current = OpenSrsReplyReader.PrivacyEnabled(stateReply)
                    ?? throw OpenSrsApiException.Undecided(OpenSrsAction.Get, stateReply.ResponseCode);
                if (current == context.Enabled)
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                await _api.SendExpectingSuccessAsync(
                    held.Connection,
                    OpenSrsCommands.SetWhoisPrivacy(held.Name, context.Enabled),
                    ct);
                return OperationResult<RegistrarRefusalReason>.Done();
            },
            ct);
    }

    /// <summary>Switches the registrar lock of a domain.</summary>
    /// <param name="context">The account, the domain and the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already in that state, not supported for a top level domain without a lock, or a refusal when the lock
    /// cannot be changed now.
    /// </returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    /// <exception cref="InvalidOperationException">The lock change is not one the plugin knows.</exception>
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _gate.ChangeAsync(
            context.Connection,
            context.Domain,
            async held => await ApplyLockAsync(held, context.Enabled, ct) switch
            {
                OpenSrsLockChange.Changed => OperationResult<RegistrarRefusalReason>.Done(),
                OpenSrsLockChange.Unchanged => OperationResult<RegistrarRefusalReason>.AlreadyDone(),
                OpenSrsLockChange.Unsupported => OperationResult<RegistrarRefusalReason>.NotSupported(),
                OpenSrsLockChange.Blocked => OperationResult<RegistrarRefusalReason>.Refused(
                    RegistrarRefusalReason.Other),
                _ => throw new InvalidOperationException("Not a lock change of the plugin."),
            },
            ct);
    }

    /// <summary>
    /// Prepares an outgoing transfer: the domain is unlocked, and OpenSRS shows its authorization code on request.
    /// </summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already prepared (also for a top level domain without a lock), or a refusal when the lock cannot be
    /// changed now.
    /// </returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    /// <exception cref="InvalidOperationException">The lock change is not one the plugin knows.</exception>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _gate.ChangeAsync(
            context.Connection,
            context.Domain,
            async held => await ApplyLockAsync(held, false, ct) switch
            {
                OpenSrsLockChange.Changed => OperationResult<RegistrarRefusalReason>.Done(),
                OpenSrsLockChange.Unchanged or OpenSrsLockChange.Unsupported
                    => OperationResult<RegistrarRefusalReason>.AlreadyDone(),
                OpenSrsLockChange.Blocked => OperationResult<RegistrarRefusalReason>.Refused(
                    RegistrarRefusalReason.TransferNotAllowed),
                _ => throw new InvalidOperationException("Not a lock change of the plugin."),
            },
            ct);
    }

    /// <summary>Reads the authorization code of a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The code, or not supported when OpenSRS has none for the domain.</returns>
    /// <exception cref="OpenSrsApiException">The answer of OpenSRS cannot be read or classified.</exception>
    public Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _gate.ReadAsync(
            context.Connection,
            context.Domain,
            async held =>
            {
                var reply = await _api.SendExpectingSuccessAsync(
                    held.Connection,
                    OpenSrsCommands.Get(held.Name, OpenSrsGetType.DomainAuthInfo),
                    ct);
                return reply.Attributes.Text(OpenSrsKeys.DomainAuthInfo) is { Length: > 0 } code
                    ? ValueResult<RegistrarEppCode, RegistrarRefusalReason>.Done(new RegistrarEppCode(code))
                    : ValueResult<RegistrarEppCode, RegistrarRefusalReason>.NotSupported();
            },
            ct);
    }

    /// <summary>Puts a domain in a wanted lock state, reading the state first.</summary>
    /// <param name="held">The domain.</param>
    /// <param name="locked">Whether the domain is to be locked.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What came of it.</returns>
    /// <exception cref="OpenSrsApiException">
    /// The status answer cannot be read, or the change is not a plain success.
    /// </exception>
    private async Task<OpenSrsLockChange> ApplyLockAsync(OpenSrsHeldDomain held, bool locked, CancellationToken ct)
    {
        var statusReply = await _api.SendAsync(
            held.Connection,
            OpenSrsCommands.Get(held.Name, OpenSrsGetType.Status),
            ct);
        var state = OpenSrsLockState.From(statusReply)
            ?? throw OpenSrsApiException.Undecided(OpenSrsAction.Get, statusReply.ResponseCode);
        if (!state.Supported)
        {
            return OpenSrsLockChange.Unsupported;
        }

        if (state.Locked == locked)
        {
            return OpenSrsLockChange.Unchanged;
        }

        if (!state.CanModify)
        {
            return OpenSrsLockChange.Blocked;
        }

        await _api.SendExpectingSuccessAsync(held.Connection, OpenSrsCommands.SetLock(held.Name, locked), ct);
        return OpenSrsLockChange.Changed;
    }
}

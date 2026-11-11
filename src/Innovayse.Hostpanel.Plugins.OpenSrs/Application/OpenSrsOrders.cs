using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Extensions;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// The operations that place or follow an order: the availability check, registration, transfer in,
/// renewal, the check on a pending order and the cancel of a transfer. The reference of a domain is
/// its normalized name. Each operation looks at what OpenSRS holds before it acts, so a repeat after a
/// lost answer finds the first attempt and answers <see cref="PanelOperationOutcome.AlreadyApplied"/>.
/// </summary>
internal sealed class OpenSrsOrders
{
    /// <summary>The port to OpenSRS.</summary>
    private readonly IOpenSrsApi _api;

    /// <summary>Finds out what the reseller holds.</summary>
    private readonly OpenSrsDirectory _directory;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsOrders"/> class.</summary>
    /// <param name="api">The port to OpenSRS.</param>
    /// <param name="directory">Finds out what the reseller holds.</param>
    public OpenSrsOrders(IOpenSrsApi api, OpenSrsDirectory directory)
    {
        _api = api;
        _directory = directory;
    }

    /// <summary>
    /// Checks whether a domain name can be registered. A registry premium
    /// name is not available, because the plugin cannot confirm its price.
    /// </summary>
    /// <param name="context">The account and the name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The availability, or a refusal.</returns>
    public async Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        if (OpenSrsConnections.From(context.Connection) is not { } connection)
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.AccessDenied);
        }

        if (OpenSrsDomainName.Parse(context.DomainName) is not { } name)
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(new RegistrarAvailability(false));
        }

        var reply = await _api.SendAsync(connection, OpenSrsCommands.Lookup(name), ct);
        return OpenSrsReplyReader.Lookup(reply) switch
        {
            OpenSrsLookupOutcome.Available => ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(
                new RegistrarAvailability(true)),
            OpenSrsLookupOutcome.Taken or OpenSrsLookupOutcome.Premium or OpenSrsLookupOutcome.WaitingRegistration =>
                ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(new RegistrarAvailability(false)),
            OpenSrsLookupOutcome.NotServiced => ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.TldNotSupported),
            _ => throw OpenSrsApiException.Undecided(OpenSrsAction.Lookup, reply.ResponseCode),
        };
    }

    /// <summary>
    /// Registers a domain, unless the reseller already holds it or an earlier attempt is still pending.
    /// </summary>
    /// <param name="context">The registration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or a refusal.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        if (OpenSrsConnections.From(context.Connection) is not { } connection)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (OpenSrsDomainName.Parse(context.DomainName) is not { } name)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.DomainUnavailable);
        }

        if (context.Years is < OpenSrsLimits.MinYears or > OpenSrsLimits.MaxYears)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        if (await _directory.FindAsync(connection, name, ct) is { } held)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(ActiveOrder(name, held));
        }

        var lookup = await _api.SendAsync(connection, OpenSrsCommands.Lookup(name), ct);
        switch (OpenSrsReplyReader.Lookup(lookup))
        {
            case OpenSrsLookupOutcome.Available:
                break;
            case OpenSrsLookupOutcome.Taken:
            case OpenSrsLookupOutcome.Premium:
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(
                    RegistrarRefusalReason.DomainUnavailable);
            case OpenSrsLookupOutcome.WaitingRegistration:
                return await EarlierAttemptAsync(connection, name, ct);
            case OpenSrsLookupOutcome.NotServiced:
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(
                    RegistrarRefusalReason.TldNotSupported);
            default:
                throw OpenSrsApiException.Undecided(OpenSrsAction.Lookup, lookup.ResponseCode);
        }

        var command = OpenSrsCommands.Register(
            name,
            context.Years,
            context.WhoisPrivacy,
            context.AutoRenew,
            context.Nameservers.Select(nameserver => nameserver.Trim().ToLowerInvariant()).ToList(),
            OpenSrsContactMapper.ToOpenSrs(context.Contact),
            OpenSrsProfileCredentials.NewUsername(),
            OpenSrsProfileCredentials.NewPassword());
        return await OrderOutcomeAsync(
            connection,
            name,
            await _api.SendAsync(connection, command, ct),
            OpenSrsRefusalScope.Register,
            ct);
    }

    /// <summary>
    /// Starts a transfer in, unless the reseller already holds the domain or a transfer is under way.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, which asks to be polled until the transfer completes, or a refusal.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        if (OpenSrsConnections.From(context.Connection) is not { } connection)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (OpenSrsDomainName.Parse(context.DomainName) is not { } name)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.TransferNotAllowed);
        }

        if (await _directory.FindAsync(connection, name, ct) is { } held)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(ActiveOrder(name, held));
        }

        var check = await _api.SendAsync(connection, OpenSrsCommands.CheckTransfer(name), ct);
        var state = OpenSrsTransferState.From(check)
            ?? throw OpenSrsApiException.Undecided(OpenSrsAction.CheckTransfer, check.ResponseCode);
        if (state.SupplierUnavailable)
        {
            throw OpenSrsApiException.Undecided(OpenSrsAction.CheckTransfer, check.ResponseCode);
        }

        if (state.IsPending)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(PendingOrder(name));
        }

        switch (state.Transferable)
        {
            case true:
                break;
            case false:
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(
                    RegistrarRefusalReason.TransferNotAllowed);
            default:
                throw OpenSrsApiException.Undecided(OpenSrsAction.CheckTransfer, check.ResponseCode);
        }

        var command = OpenSrsCommands.Transfer(
            name,
            context.EppCode,
            context.WhoisPrivacy,
            OpenSrsContactMapper.ToOpenSrs(context.Contact),
            OpenSrsProfileCredentials.NewUsername(),
            OpenSrsProfileCredentials.NewPassword());
        return await OrderOutcomeAsync(
            connection,
            name,
            await _api.SendAsync(connection, command, ct),
            OpenSrsRefusalScope.Transfer,
            ct);
    }

    /// <summary>Renews a domain, unless its expiry already is at or past the host's expiry plus the years.</summary>
    /// <param name="context">The renewal.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order with the new expiry when OpenSRS reports one, not found, or a refusal.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        if (OpenSrsConnections.From(context.Connection) is not { } connection)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (OpenSrsDomainName.Parse(context.Domain.Name) is not { } name
            || await _directory.FindAsync(connection, name, ct) is not { } held)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
        }

        if (context.Years is < OpenSrsLimits.MinYears or > OpenSrsLimits.MaxYears)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        if (held.ExpiresAt is not { } expiry || held.AutoRenew is not { } autoRenew)
        {
            throw OpenSrsApiException.Incomplete(OpenSrsAction.Get);
        }

        if (context.CurrentExpiresAt is { } before && expiry >= before.AddYears(context.Years))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(ActiveOrder(name, held));
        }

        var reply = await _api.SendAsync(
            connection,
            OpenSrsCommands.Renew(name, context.Years, autoRenew, expiry.Year),
            ct);
        if (reply.IsOk)
        {
            var renewed = OpenSrsDates.Parse(reply.Attributes.Text(OpenSrsKeys.RegistrationExpirationDate));
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(
                new RegistrarOrder(name.Value, renewed, false));
        }

        if (!reply.IsSuccess && reply.Is(OpenSrsResponseCode.AlreadyRenewed))
        {
            var after = await _directory.FindAsync(connection, name, ct)
                ?? throw OpenSrsApiException.Undecided(OpenSrsAction.Renew, reply.ResponseCode);
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(
                new RegistrarOrder(name.Value, after.ExpiresAt, false));
        }

        if (OpenSrsRefusals.For(OpenSrsRefusalScope.Renew, reply) is { } reason)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
        }

        throw OpenSrsApiException.Undecided(OpenSrsAction.Renew, reply.ResponseCode);
    }

    /// <summary>Asks whether a registration or transfer that was accepted but not finished is now active.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, still asking to be polled while OpenSRS works on it, or not found.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        if (OpenSrsConnections.From(context.Connection) is not { } connection)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (OpenSrsDomainName.Parse(context.Domain.Name) is not { } name)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
        }

        if (await _directory.FindAsync(connection, name, ct) is { } held)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(ActiveOrder(name, held));
        }

        var check = await _api.SendAsync(connection, OpenSrsCommands.CheckTransfer(name), ct);
        var state = OpenSrsTransferState.From(check)
            ?? throw OpenSrsApiException.Undecided(OpenSrsAction.CheckTransfer, check.ResponseCode);
        if (state.IsPending)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(PendingOrder(name));
        }

        var orders = await _api.SendAsync(connection, OpenSrsCommands.OrdersByDomain(name), ct);
        return OpenSrsReplyReader.HasPendingOrder(orders) switch
        {
            true => ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(PendingOrder(name)),
            false => ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound(),
            null => throw OpenSrsApiException.Undecided(OpenSrsAction.GetOrdersByDomain, orders.ResponseCode),
        };
    }

    /// <summary>Cancels a transfer in that waits for the approval of the owner.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Done, already cancelled, not found for a domain without a transfer,
    /// or a refusal for a transfer that can no longer be cancelled.
    /// </returns>
    public async Task<OperationResult<RegistrarRefusalReason>> CancelTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        if (OpenSrsConnections.From(context.Connection) is not { } connection)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (OpenSrsDomainName.Parse(context.Domain.Name) is not { } name)
        {
            return OperationResult<RegistrarRefusalReason>.NotFound();
        }

        var check = await _api.SendAsync(connection, OpenSrsCommands.CheckTransfer(name), ct);
        var state = OpenSrsTransferState.From(check)
            ?? throw OpenSrsApiException.Undecided(OpenSrsAction.CheckTransfer, check.ResponseCode);
        switch (state.Status)
        {
            case OpenSrsTransferStatus.PendingOwner:
                await _api.SendExpectingSuccessAsync(
                    connection,
                    OpenSrsCommands.CancelTransfer(name, connection.Username),
                    ct);
                return OperationResult<RegistrarRefusalReason>.Done();
            case OpenSrsTransferStatus.Cancelled:
                return OperationResult<RegistrarRefusalReason>.AlreadyDone();
            case OpenSrsTransferStatus.Undefined:
                return OperationResult<RegistrarRefusalReason>.NotFound();
            default:
                return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.TransferNotAllowed);
        }
    }

    /// <summary>Builds the order of a domain that is active, with its expiry.</summary>
    /// <param name="name">The domain.</param>
    /// <param name="held">What OpenSRS reports about it.</param>
    /// <returns>The order.</returns>
    private static RegistrarOrder ActiveOrder(OpenSrsDomainName name, OpenSrsDomainInfo held)
    {
        return new RegistrarOrder(name.Value, held.ExpiresAt, false);
    }

    /// <summary>Builds the order of a domain that OpenSRS has accepted but not finished.</summary>
    /// <param name="name">The domain.</param>
    /// <returns>The order, with no expiry, that asks to be polled.</returns>
    private static RegistrarOrder PendingOrder(OpenSrsDomainName name)
    {
        return new RegistrarOrder(name.Value, null, true);
    }

    /// <summary>
    /// Answers for a name that is taken by a registration waiting at an asynchronous registry: ours, or someone else's.
    /// </summary>
    /// <param name="connection">The account.</param>
    /// <param name="name">The domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The pending order when the reseller has one for the domain, otherwise a refusal as taken.</returns>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> EarlierAttemptAsync(
        OpenSrsConnection connection,
        OpenSrsDomainName name,
        CancellationToken ct)
    {
        var orders = await _api.SendAsync(connection, OpenSrsCommands.OrdersByDomain(name), ct);
        return OpenSrsReplyReader.HasPendingOrder(orders) switch
        {
            true => ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(PendingOrder(name)),
            false => ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(
                RegistrarRefusalReason.DomainUnavailable),
            null => throw OpenSrsApiException.Undecided(OpenSrsAction.GetOrdersByDomain, orders.ResponseCode),
        };
    }

    /// <summary>Turns the answer to a registration or transfer order into the answer of the operation.</summary>
    /// <param name="connection">The account.</param>
    /// <param name="name">The domain.</param>
    /// <param name="reply">The answer to the order.</param>
    /// <param name="scope">The kind of order.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order, or a refusal.</returns>
    /// <exception cref="OpenSrsApiException">OpenSRS queued the order, or its answer cannot be classified.</exception>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> OrderOutcomeAsync(
        OpenSrsConnection connection,
        OpenSrsDomainName name,
        OpenSrsReply reply,
        OpenSrsRefusalScope scope,
        CancellationToken ct)
    {
        switch (OpenSrsReplyReader.Registration(reply))
        {
            case OpenSrsRegistrationOutcome.Completed:
                var held = await _directory.FindAsync(connection, name, ct);
                if (held is not null)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(ActiveOrder(name, held));
                }

                // A transfer in is not complete when it is accepted; a registration that is not listed is unknown.
                return scope == OpenSrsRefusalScope.Transfer
                    ? ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(PendingOrder(name))
                    : throw OpenSrsApiException.Undecided(OpenSrsAction.SwRegister, reply.ResponseCode);
            case OpenSrsRegistrationOutcome.Pending:
                return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(PendingOrder(name));
            case OpenSrsRegistrationOutcome.Queued:
                throw OpenSrsApiException.Queued();
            case OpenSrsRegistrationOutcome.Rejected:
                if (OpenSrsRefusals.For(scope, reply) is { } reason)
                {
                    return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(reason);
                }

                throw OpenSrsApiException.Undecided(OpenSrsAction.SwRegister, reply.ResponseCode);
            default:
                throw OpenSrsApiException.Undecided(OpenSrsAction.SwRegister, reply.ResponseCode);
        }
    }
}

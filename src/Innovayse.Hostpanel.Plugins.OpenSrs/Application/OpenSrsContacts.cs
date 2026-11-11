using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// The operations on the registrant contact of a domain. The contact is personal data, so it is never logged and never
/// put in an exception.
/// </summary>
internal sealed class OpenSrsContacts
{
    /// <summary>The port to OpenSRS.</summary>
    private readonly IOpenSrsApi _api;

    /// <summary>The door to a domain the reseller holds.</summary>
    private readonly OpenSrsDomainGate _gate;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsContacts"/> class.</summary>
    /// <param name="api">The port to OpenSRS.</param>
    /// <param name="gate">The door to a domain the reseller holds.</param>
    public OpenSrsContacts(IOpenSrsApi api, OpenSrsDomainGate gate)
    {
        _api = api;
        _gate = gate;
    }

    /// <summary>Reads the owner contact OpenSRS holds for a domain.</summary>
    /// <param name="context">The account and the domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The contact, or not found when OpenSRS holds none.</returns>
    public Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _gate.ReadAsync(
            context.Connection,
            context.Domain,
            held =>
            {
                if (held.Info.Owner is not { } owner)
                {
                    return Task.FromResult(ValueResult<RegistrarContact, RegistrarRefusalReason>.NotFound());
                }

                var contact = OpenSrsContactMapper.ToContact(owner)
                    ?? throw OpenSrsApiException.Incomplete(OpenSrsAction.Get);
                return Task.FromResult(ValueResult<RegistrarContact, RegistrarRefusalReason>.Done(contact));
            },
            ct);
    }

    /// <summary>Replaces the owner contact of a domain, and the administrative and billing contacts with it.</summary>
    /// <param name="context">The account, the domain and the contact.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Done, already that contact, or a refusal.</returns>
    public Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(
        RegistrarContactContext context,
        CancellationToken ct)
    {
        return _gate.ChangeAsync(
            context.Connection,
            context.Domain,
            async held =>
            {
                var wanted = OpenSrsContactMapper.Normalize(context.Contact);
                if (held.Info.Owner is { } owner && OpenSrsContactMapper.ToContact(owner) is { } current
                    && OpenSrsContactMapper.Normalize(current) == wanted)
                {
                    return OperationResult<RegistrarRefusalReason>.AlreadyDone();
                }

                var reply = await _api.SendAsync(
                    held.Connection,
                    OpenSrsCommands.SetContact(held.Name, OpenSrsContactMapper.ToOpenSrs(wanted)),
                    ct);
                return Judge(held, reply);
            },
            ct);
    }

    /// <summary>
    /// Judges the answer to a contact change. The change is done only when the answer succeeded and the entry for the
    /// domain says so too, because OpenSRS reports the outcome per domain.
    /// </summary>
    /// <param name="held">The domain.</param>
    /// <param name="reply">The answer.</param>
    /// <returns>Done, or a refusal.</returns>
    /// <exception cref="OpenSrsApiException">The answer cannot be classified.</exception>
    private static OperationResult<RegistrarRefusalReason> Judge(OpenSrsHeldDomain held, OpenSrsReply reply)
    {
        if (reply.IsOk)
        {
            var entry = reply.Attributes.Assoc(OpenSrsKeys.Details)?.Assoc(held.Name.Value);
            if (entry is null
                || !int.TryParse(
                    entry.Text(OpenSrsKeys.ResponseCode),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var code))
            {
                throw OpenSrsApiException.Incomplete(OpenSrsAction.Modify);
            }

            var entryReply = new OpenSrsReply(code == (int)OpenSrsResponseCode.Success, code, OpenSrsAssoc.Empty);
            return entryReply.IsOk ? OperationResult<RegistrarRefusalReason>.Done() : Refusal(entryReply);
        }

        return Refusal(reply);
    }

    /// <summary>Turns an answer that did not carry out the change into a refusal.</summary>
    /// <param name="reply">The answer, or the outcome OpenSRS reports for the domain.</param>
    /// <returns>The refusal.</returns>
    /// <exception cref="OpenSrsApiException">The code has no clear meaning for a contact change.</exception>
    private static OperationResult<RegistrarRefusalReason> Refusal(OpenSrsReply reply)
    {
        if (OpenSrsRefusals.For(OpenSrsRefusalScope.Contact, reply) is { } reason)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(reason);
        }

        throw OpenSrsApiException.Undecided(OpenSrsAction.Modify, reply.ResponseCode);
    }
}

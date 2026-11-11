using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// Chooses the reason of a refusal from the response code and the kind of command. Only codes the
/// response code list gives a clear meaning are mapped; every other code is left to the caller,
/// who throws. The text of the answer is never read, because it can echo what the caller sent.
/// </summary>
internal static class OpenSrsRefusals
{
    /// <summary>Chooses the reason of a refusal.</summary>
    /// <param name="scope">The kind of command that was refused.</param>
    /// <param name="reply">The answer.</param>
    /// <returns>
    /// The reason, or <see langword="null"/> when the answer is
    /// a success or the code has no clear meaning for the scope.
    /// </returns>
    public static RegistrarRefusalReason? For(OpenSrsRefusalScope scope, OpenSrsReply reply)
    {
        if (reply.IsSuccess)
        {
            return null;
        }

        return scope switch
        {
            OpenSrsRefusalScope.Register => Register(reply),
            OpenSrsRefusalScope.Transfer => Transfer(reply),
            OpenSrsRefusalScope.Renew => Renew(reply),
            OpenSrsRefusalScope.Contact => reply.IsAnyOf(
                OpenSrsResponseCode.ContactRejected,
                OpenSrsResponseCode.InvalidData,
                OpenSrsResponseCode.ContactFormatInvalid,
                OpenSrsResponseCode.ContactCreationFailed) ? RegistrarRefusalReason.ContactInvalid : null,
            OpenSrsRefusalScope.Nameservers => reply.Is(OpenSrsResponseCode.InvalidData)
                ? RegistrarRefusalReason.NameserverInvalid : null,
            _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Not a scope of the plugin."),
        };
    }

    /// <summary>Chooses the reason of a refused registration.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns>The reason, or <see langword="null"/> for a code without a clear meaning.</returns>
    private static RegistrarRefusalReason? Register(OpenSrsReply reply)
    {
        if (reply.Is(OpenSrsResponseCode.InsufficientFunds))
        {
            return RegistrarRefusalReason.InsufficientFunds;
        }

        if (ContactCodes(reply))
        {
            return RegistrarRefusalReason.ContactInvalid;
        }

        if (reply.Is(OpenSrsResponseCode.DomainAlreadyRegistered))
        {
            return RegistrarRefusalReason.DomainUnavailable;
        }

        return reply.Is(OpenSrsResponseCode.TldNotServiced) ? RegistrarRefusalReason.TldNotSupported : null;
    }

    /// <summary>Chooses the reason of a refused transfer in.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns>The reason, or <see langword="null"/> for a code without a clear meaning.</returns>
    private static RegistrarRefusalReason? Transfer(OpenSrsReply reply)
    {
        if (reply.Is(OpenSrsResponseCode.InsufficientFunds))
        {
            return RegistrarRefusalReason.InsufficientFunds;
        }

        if (ContactCodes(reply))
        {
            return RegistrarRefusalReason.ContactInvalid;
        }

        if (reply.IsAnyOf(OpenSrsResponseCode.DomainNotTransferable, OpenSrsResponseCode.TransferBlocked))
        {
            return RegistrarRefusalReason.TransferNotAllowed;
        }

        return reply.Is(OpenSrsResponseCode.TldNotServiced) ? RegistrarRefusalReason.TldNotSupported : null;
    }

    /// <summary>Chooses the reason of a refused renewal.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns>The reason, or <see langword="null"/> for a code without a clear meaning.</returns>
    private static RegistrarRefusalReason? Renew(OpenSrsReply reply)
    {
        if (reply.Is(OpenSrsResponseCode.InsufficientFunds))
        {
            return RegistrarRefusalReason.InsufficientFunds;
        }

        return reply.IsAnyOf(OpenSrsResponseCode.ObjectMissing, OpenSrsResponseCode.TldNotServiced)
            ? RegistrarRefusalReason.TldNotSupported : null;
    }

    /// <summary>Tells whether the code says the contact of an order was rejected.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns><see langword="true"/> for a contact code that is not ambiguous in an order.</returns>
    private static bool ContactCodes(OpenSrsReply reply)
    {
        return reply.IsAnyOf(
            OpenSrsResponseCode.ContactRejected,
            OpenSrsResponseCode.ContactFormatInvalid,
            OpenSrsResponseCode.ContactCreationFailed);
    }
}

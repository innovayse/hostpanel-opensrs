using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// Chooses the reason of a refusal from the response code and the kind of command. Only codes the response code list
/// gives a clear meaning are mapped; every other code is left to the caller, who throws. The text of the answer is
/// never read, because it can echo what the caller sent.
/// </summary>
internal static class OpenSrsRefusals
{
    /// <summary>Chooses the reason of a refusal.</summary>
    /// <param name="scope">The kind of command that was refused.</param>
    /// <param name="reply">The answer.</param>
    /// <returns>
    /// The reason, or <see langword="null"/> for a success and for a code without a clear meaning in the scope.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The scope is not one of the plugin.</exception>
    public static RegistrarRefusalReason? For(OpenSrsRefusalScope scope, OpenSrsReply reply)
    {
        return reply.IsSuccess ? null : For(scope, reply.ResponseCode);
    }

    /// <summary>
    /// Chooses the reason of a refusal from a response code alone, for an outcome OpenSRS reports per domain inside a
    /// successful answer.
    /// </summary>
    /// <param name="scope">The kind of command that was refused.</param>
    /// <param name="responseCode">The response code of the failed outcome.</param>
    /// <returns>The reason, or <see langword="null"/> for a code without a clear meaning in the scope.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The scope is not one of the plugin.</exception>
    public static RegistrarRefusalReason? For(OpenSrsRefusalScope scope, int responseCode)
    {
        var code = (OpenSrsResponseCode)responseCode;
        return scope switch
        {
            OpenSrsRefusalScope.Register => Register(code),
            OpenSrsRefusalScope.Transfer => Transfer(code),
            OpenSrsRefusalScope.Renew => Renew(code),
            OpenSrsRefusalScope.Contact => ContactCodes(code) ? RegistrarRefusalReason.ContactInvalid : null,
            _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Not a scope of the plugin."),
        };
    }

    /// <summary>Chooses the reason of a refused registration.</summary>
    /// <param name="code">The response code, which can be one the enumeration does not list.</param>
    /// <returns>The reason, or <see langword="null"/> for a code without a clear meaning.</returns>
    private static RegistrarRefusalReason? Register(OpenSrsResponseCode code)
    {
        if (code == OpenSrsResponseCode.InsufficientFunds)
        {
            return RegistrarRefusalReason.InsufficientFunds;
        }

        if (ContactCodes(code))
        {
            return RegistrarRefusalReason.ContactInvalid;
        }

        if (code == OpenSrsResponseCode.DomainAlreadyRegistered)
        {
            return RegistrarRefusalReason.DomainUnavailable;
        }

        return code == OpenSrsResponseCode.TldNotServiced ? RegistrarRefusalReason.TldNotSupported : null;
    }

    /// <summary>Chooses the reason of a refused transfer in.</summary>
    /// <param name="code">The response code, which can be one the enumeration does not list.</param>
    /// <returns>The reason, or <see langword="null"/> for a code without a clear meaning.</returns>
    private static RegistrarRefusalReason? Transfer(OpenSrsResponseCode code)
    {
        if (code == OpenSrsResponseCode.InsufficientFunds)
        {
            return RegistrarRefusalReason.InsufficientFunds;
        }

        if (ContactCodes(code))
        {
            return RegistrarRefusalReason.ContactInvalid;
        }

        if (code is OpenSrsResponseCode.DomainNotTransferable or OpenSrsResponseCode.TransferBlocked)
        {
            return RegistrarRefusalReason.TransferNotAllowed;
        }

        return code == OpenSrsResponseCode.TldNotServiced ? RegistrarRefusalReason.TldNotSupported : null;
    }

    /// <summary>Chooses the reason of a refused renewal.</summary>
    /// <param name="code">The response code, which can be one the enumeration does not list.</param>
    /// <returns>The reason, or <see langword="null"/> for a code without a clear meaning.</returns>
    private static RegistrarRefusalReason? Renew(OpenSrsResponseCode code)
    {
        if (code == OpenSrsResponseCode.InsufficientFunds)
        {
            return RegistrarRefusalReason.InsufficientFunds;
        }

        return code == OpenSrsResponseCode.TldNotServiced ? RegistrarRefusalReason.TldNotSupported : null;
    }

    /// <summary>Tells whether the code says the contact of a command was rejected.</summary>
    /// <param name="code">The response code, which can be one the enumeration does not list.</param>
    /// <returns><see langword="true"/> for a contact code that is not ambiguous.</returns>
    private static bool ContactCodes(OpenSrsResponseCode code)
    {
        return code is OpenSrsResponseCode.ContactRejected
            or OpenSrsResponseCode.ContactFormatInvalid
            or OpenSrsResponseCode.ContactCreationFailed;
    }
}

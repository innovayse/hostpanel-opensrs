using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// A call to OpenSRS whose outcome the plugin does not know. The host treats it as an unfinished operation and retries
/// it, which is safe because the operations of the plugin read what OpenSRS holds before they act. The message names
/// the kind of failure and, where it helps, the command and a number. It never holds a response text, a credential or
/// data of a contact, because OpenSRS texts can echo what was sent.
/// </summary>
internal sealed class OpenSrsApiException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="OpenSrsApiException"/> class.</summary>
    /// <param name="failure">The kind of failure.</param>
    /// <param name="message">The message, free of secrets.</param>
    /// <param name="inner">The exception that caused the failure, or <see langword="null"/>.</param>
    private OpenSrsApiException(OpenSrsApiFailure failure, string message, Exception? inner)
        : base(message, inner)
    {
        Failure = failure;
    }

    /// <summary>Gets the kind of failure.</summary>
    public OpenSrsApiFailure Failure { get; }

    /// <summary>
    /// Builds the failure of a request that could not be sent or an answer that could not be read. The exception of the
    /// transport is not kept: its text could name the address or echo the request.
    /// </summary>
    /// <returns>The exception to throw.</returns>
    public static OpenSrsApiException Transport()
    {
        return new OpenSrsApiException(
            OpenSrsApiFailure.Transport,
            "OpenSRS could not be reached or its answer could not be read.",
            null);
    }

    /// <summary>Builds the failure of an answer with an HTTP status other than 200.</summary>
    /// <param name="status">The HTTP status code.</param>
    /// <returns>The exception to throw.</returns>
    public static OpenSrsApiException HttpStatus(int status)
    {
        return new OpenSrsApiException(
            OpenSrsApiFailure.HttpStatus,
            $"OpenSRS answered with HTTP status {status}.",
            null);
    }

    /// <summary>
    /// Builds the failure of an exchange that ended at an address that is not a host of OpenSRS, because the request
    /// was redirected. The address is not kept: it is chosen by whoever redirected.
    /// </summary>
    /// <returns>The exception to throw.</returns>
    public static OpenSrsApiException Redirected()
    {
        return new OpenSrsApiException(
            OpenSrsApiFailure.Redirected,
            "The exchange with OpenSRS ended at an address that is not a host of OpenSRS.",
            null);
    }

    /// <summary>Builds the failure of an answer that is not a document of the OpenSRS protocol.</summary>
    /// <returns>The exception to throw.</returns>
    public static OpenSrsApiException Malformed()
    {
        return new OpenSrsApiException(
            OpenSrsApiFailure.Malformed,
            "OpenSRS answered with something that is not a document of its protocol.",
            null);
    }

    /// <summary>Builds the failure of a reseller that OpenSRS did not authenticate.</summary>
    /// <returns>The exception to throw.</returns>
    public static OpenSrsApiException Authentication()
    {
        return new OpenSrsApiException(
            OpenSrsApiFailure.Authentication,
            "OpenSRS did not authenticate the reseller.",
            null);
    }

    /// <summary>Builds the failure of a command whose answer the plugin cannot classify.</summary>
    /// <param name="action">The command.</param>
    /// <param name="responseCode">The response code OpenSRS answered.</param>
    /// <returns>The exception to throw.</returns>
    public static OpenSrsApiException Undecided(OpenSrsAction action, int responseCode)
    {
        return new OpenSrsApiException(
            OpenSrsApiFailure.Undecided,
            $"OpenSRS answered {OpenSrsWireNames.For(action)} with response code {responseCode}, which the plugin "
                + $"does not classify.",
            null);
    }

    /// <summary>Builds the failure of an answer that succeeded but lacks a field the plugin needs.</summary>
    /// <param name="action">The command.</param>
    /// <returns>The exception to throw.</returns>
    public static OpenSrsApiException Incomplete(OpenSrsAction action)
    {
        return new OpenSrsApiException(
            OpenSrsApiFailure.Malformed,
            $"OpenSRS answered {OpenSrsWireNames.For(action)} without a field the plugin needs.",
            null);
    }

    /// <summary>
    /// Builds the failure of an order that OpenSRS put in the pending queue instead of carrying it out.
    /// </summary>
    /// <returns>The exception to throw.</returns>
    public static OpenSrsApiException Queued()
    {
        return new OpenSrsApiException(
            OpenSrsApiFailure.Queued,
            "OpenSRS put the order in its pending queue instead of carrying it out. Check the pending orders of the "
                + "reseller account.",
            null);
    }

    /// <summary>Builds the failure of a command that holds data XML cannot carry.</summary>
    /// <returns>The exception to throw.</returns>
    public static OpenSrsApiException InvalidRequest()
    {
        return new OpenSrsApiException(
            OpenSrsApiFailure.InvalidRequest,
            "The command holds a character that XML cannot carry, so nothing was sent.",
            null);
    }
}

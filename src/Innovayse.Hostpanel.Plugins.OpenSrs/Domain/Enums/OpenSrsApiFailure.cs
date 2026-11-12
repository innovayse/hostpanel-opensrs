namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>
/// Why a call to OpenSRS ended without an answer the plugin can act on. The values start at 1 and 0 is not valid.
/// </summary>
internal enum OpenSrsApiFailure
{
    /// <summary>The request could not be sent or the answer could not be read: refused, timed out or cut off.</summary>
    Transport = 1,

    /// <summary>OpenSRS answered with an HTTP status other than 200.</summary>
    HttpStatus = 2,

    /// <summary>The answer is not a document of the OpenSRS protocol, or is larger than the plugin reads.</summary>
    Malformed = 3,

    /// <summary>OpenSRS did not authenticate the reseller.</summary>
    Authentication = 4,

    /// <summary>OpenSRS answered a command with a response code the plugin does not classify.</summary>
    Undecided = 5,

    /// <summary>OpenSRS accepted an order but put it in the pending queue instead of carrying it out.</summary>
    Queued = 6,

    /// <summary>The command holds data that XML cannot carry, so nothing was sent.</summary>
    InvalidRequest = 7,

    /// <summary>The request was redirected to an address that is not a host of OpenSRS.</summary>
    Redirected = 8,
}

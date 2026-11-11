namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>
/// What the answer to a registration or transfer order says. The values start at 1 and 0 is not valid.
/// </summary>
internal enum OpenSrsRegistrationOutcome
{
    /// <summary>The order was carried out.</summary>
    Completed = 1,

    /// <summary>
    /// The order was accepted but is not finished: an asynchronous registry, or a transfer, works on it.
    /// </summary>
    Pending = 2,

    /// <summary>OpenSRS put the order in the pending queue instead of carrying it out.</summary>
    Queued = 3,

    /// <summary>OpenSRS refused the order; the response code says why.</summary>
    Rejected = 4,

    /// <summary>The answer is none of the above and the plugin cannot tell what it means.</summary>
    Undecided = 5,
}

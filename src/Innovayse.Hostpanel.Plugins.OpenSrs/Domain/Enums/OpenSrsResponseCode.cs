namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>
/// The response codes of the OpenSRS XML API that the plugin classifies, taken from the published response code list. A
/// code that is not listed here is never guessed at: the plugin treats it as an answer it does not know and throws.
/// </summary>
internal enum OpenSrsResponseCode
{
    /// <summary>The command succeeded.</summary>
    Success = 200,

    /// <summary>The domain is available.</summary>
    DomainAvailable = 210,

    /// <summary>The domain is taken.</summary>
    DomainTaken = 211,

    /// <summary>A modification asked for the state the domain already has: nothing to do.</summary>
    NothingToDo = 220,

    /// <summary>The domain is taken because a registration for it waits at an asynchronous registry.</summary>
    WaitingRegistration = 221,

    /// <summary>The command was accepted for processing at an asynchronous registry.</summary>
    AcceptedForProcessing = 250,

    /// <summary>The reseller was not authenticated.</summary>
    ResellerAuthenticationFailed = 410,

    /// <summary>The contact could not be created, for example because of the phone number format.</summary>
    ContactRejected = 420,

    /// <summary>The reseller account has too little balance for the order.</summary>
    InsufficientFunds = 440,

    /// <summary>The data of the command was invalid, in a way that depends on the command.</summary>
    InvalidData = 465,

    /// <summary>The contact format or type is not supported for the domain.</summary>
    ContactFormatInvalid = 470,

    /// <summary>
    /// The domain, or another object the command named, is not held by the reseller or does not exist.
    /// </summary>
    ObjectMissing = 480,

    /// <summary>The domain is already registered.</summary>
    DomainAlreadyRegistered = 485,

    /// <summary>The domain cannot be transferred.</summary>
    DomainNotTransferable = 487,

    /// <summary>
    /// The domain cannot be transferred now, for example because it is too young, locked or in dispute.
    /// </summary>
    TransferBlocked = 552,

    /// <summary>The domain was already renewed for the expiry year the command named.</summary>
    AlreadyRenewed = 555,

    /// <summary>The contact could not be created for the top level domain.</summary>
    ContactCreationFailed = 599,

    /// <summary>The top level domain could not be extracted or is not serviced by OpenSRS.</summary>
    TldNotServiced = 701,
}

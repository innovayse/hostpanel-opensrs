namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

/// <summary>The state of the latest transfer in of a domain. The values start at 1 and 0 is not valid.</summary>
internal enum OpenSrsTransferStatus
{
    /// <summary>No transfer exists for the domain.</summary>
    Undefined = 1,

    /// <summary>The transfer waits for the approval of the domain owner.</summary>
    PendingOwner = 2,

    /// <summary>The transfer waits for the approval of OpenSRS staff.</summary>
    PendingAdmin = 3,

    /// <summary>The transfer waits for the registry.</summary>
    PendingRegistry = 4,

    /// <summary>The transfer completed.</summary>
    Completed = 5,

    /// <summary>The transfer was cancelled.</summary>
    Cancelled = 6,
}

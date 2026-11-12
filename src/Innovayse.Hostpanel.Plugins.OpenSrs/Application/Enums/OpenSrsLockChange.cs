namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Enums;

/// <summary>
/// What an attempt to put a domain in a wanted lock state came to. The values start at 1 and 0 is not valid.
/// </summary>
internal enum OpenSrsLockChange
{
    /// <summary>The lock was changed now.</summary>
    Changed = 1,

    /// <summary>The domain already had the wanted lock state.</summary>
    Unchanged = 2,

    /// <summary>The top level domain has no lock.</summary>
    Unsupported = 3,

    /// <summary>The lock cannot be changed now.</summary>
    Blocked = 4,
}

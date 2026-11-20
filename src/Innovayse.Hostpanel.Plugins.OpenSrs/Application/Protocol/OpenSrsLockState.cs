namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>What the status query of a domain answers about its lock.</summary>
internal sealed class OpenSrsLockState
{
    /// <summary>Initializes a new instance of the <see cref="OpenSrsLockState"/> class.</summary>
    /// <param name="supported">Whether the top level domain supports locking.</param>
    /// <param name="canModify">Whether the lock can be changed now.</param>
    /// <param name="locked">Whether the domain is locked.</param>
    private OpenSrsLockState(bool supported, bool canModify, bool locked)
    {
        Supported = supported;
        CanModify = canModify;
        Locked = locked;
    }

    /// <summary>Gets a value that says the top level domain supports locking.</summary>
    public bool Supported { get; }

    /// <summary>Gets a value that says the lock can be changed now.</summary>
    public bool CanModify { get; }

    /// <summary>Gets a value that says the domain is locked.</summary>
    public bool Locked { get; }

    /// <summary>Reads the answer to a status query.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns>
    /// The lock state, or <see langword="null"/> when the answer is not a success or lacks one of the three flags.
    /// </returns>
    public static OpenSrsLockState? From(OpenSrsReply reply)
    {
        if (!reply.IsOk)
        {
            return null;
        }

        var supported = OpenSrsFlags.Read(reply.Attributes.Text(OpenSrsKeys.DomainSupports));
        var canModify = OpenSrsFlags.Read(reply.Attributes.Text(OpenSrsKeys.CanModify));
        var locked = OpenSrsFlags.Read(reply.Attributes.Text(OpenSrsKeys.LockState));
        if (supported is null || canModify is null || locked is null)
        {
            return null;
        }

        return new OpenSrsLockState(supported.Value, canModify.Value, locked.Value);
    }
}

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support.Enums;

/// <summary>How the fake OpenSRS answers a new registration.</summary>
internal enum FakeRegisterMode
{
    /// <summary>It registers the domain at once.</summary>
    Complete = 1,

    /// <summary>It accepts the order for an asynchronous registry and registers nothing yet.</summary>
    Asynchronous = 2,

    /// <summary>It succeeds but forces the order into the pending queue.</summary>
    ForcedPending = 3,

    /// <summary>It refuses with the code in <see cref="FakeOpenSrsServer.RejectCode"/>.</summary>
    Rejected = 4,
}

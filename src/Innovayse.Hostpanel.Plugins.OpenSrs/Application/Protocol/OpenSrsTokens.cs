namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>The words OpenSRS uses as values in its answers.</summary>
internal static class OpenSrsTokens
{
    /// <summary>The status of a lookup of a domain that can be registered.</summary>
    public const string Available = "available";

    /// <summary>The status of a lookup of a domain that is taken.</summary>
    public const string Taken = "taken";

    /// <summary>The reason a lookup gives for a registry premium name.</summary>
    public const string PremiumName = "Premium Name";

    /// <summary>The transfer status of a domain without a transfer.</summary>
    public const string TransferUndefined = "undef";

    /// <summary>The transfer status of a transfer that waits for the owner.</summary>
    public const string TransferPendingOwner = "pending_owner";

    /// <summary>The transfer status of a transfer that waits for OpenSRS staff.</summary>
    public const string TransferPendingAdmin = "pending_admin";

    /// <summary>The transfer status of a transfer that waits for the registry.</summary>
    public const string TransferPendingRegistry = "pending_registry";

    /// <summary>The transfer status of a completed transfer.</summary>
    public const string TransferCompleted = "completed";

    /// <summary>The transfer status of a cancelled transfer.</summary>
    public const string TransferCancelled = "cancelled";

    /// <summary>The status of an order that waits.</summary>
    public const string OrderPending = "pending";

    /// <summary>The status of an order that waits for a registry answer.</summary>
    public const string OrderWaiting = "waiting";

    /// <summary>The status of an order that waits for a fax.</summary>
    public const string OrderPendingFax = "pending_fax";

    /// <summary>The status of a Canadian order that waits for the owner.</summary>
    public const string OrderOwnerApproval = "ca_owner_approval";

    /// <summary>The kind of an order that registers a new domain.</summary>
    public const string OrderTypeNew = "new";

    /// <summary>The kind of an order that transfers a domain in.</summary>
    public const string OrderTypeTransfer = "transfer";

    /// <summary>The state of WHOIS privacy when it is on.</summary>
    public const string PrivacyEnabled = "enabled";

    /// <summary>The state of WHOIS privacy when it is off.</summary>
    public const string PrivacyDisabled = "disabled";

    /// <summary>The state of WHOIS privacy while it is being switched on.</summary>
    public const string PrivacyEnabling = "enabling";

    /// <summary>The state of WHOIS privacy while it is being switched off.</summary>
    public const string PrivacyDisabling = "disabling";

    /// <summary>The wanted state that switches WHOIS privacy on.</summary>
    public const string PrivacyEnable = "enable";

    /// <summary>The wanted state that switches WHOIS privacy off.</summary>
    public const string PrivacyDisable = "disable";
}

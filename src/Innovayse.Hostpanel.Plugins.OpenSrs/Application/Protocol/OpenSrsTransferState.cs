using Innovayse.Hostpanel.Plugins.OpenSrs.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// What a transfer check answers: whether the domain can be transferred in, and how a transfer under way stands.
/// </summary>
internal sealed class OpenSrsTransferState
{
    /// <summary>Initializes a new instance of the <see cref="OpenSrsTransferState"/> class.</summary>
    /// <param name="supplierUnavailable">
    /// Whether OpenSRS says the supplier of the top level domain is unavailable.
    /// </param>
    /// <param name="transferable">
    /// Whether the domain can be transferred in, or <see langword="null"/> when the answer does not say.
    /// </param>
    /// <param name="status">The state of the latest transfer.</param>
    /// <param name="responseCode">The response code of the answer the state was read from.</param>
    private OpenSrsTransferState(
        bool supplierUnavailable,
        bool? transferable,
        OpenSrsTransferStatus status,
        int responseCode)
    {
        SupplierUnavailable = supplierUnavailable;
        Transferable = transferable;
        Status = status;
        ResponseCode = responseCode;
    }

    /// <summary>
    /// Gets a value that says the supplier of the top level domain is unavailable, so the answer proves nothing.
    /// </summary>
    public bool SupplierUnavailable { get; }

    /// <summary>
    /// Gets whether the domain can be transferred in, or <see langword="null"/> when the answer does not say.
    /// </summary>
    public bool? Transferable { get; }

    /// <summary>Gets the state of the latest transfer of the domain.</summary>
    public OpenSrsTransferStatus Status { get; }

    /// <summary>Gets the response code of the answer the state was read from, for a failure to report.</summary>
    public int ResponseCode { get; }

    /// <summary>Gets a value that says a transfer is under way and not complete.</summary>
    public bool IsPending =>
        Status is OpenSrsTransferStatus.PendingOwner or OpenSrsTransferStatus.PendingAdmin
            or OpenSrsTransferStatus.PendingRegistry;

    /// <summary>Reads the answer to a transfer check.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns>
    /// The state, or <see langword="null"/> when the answer is not a success or its status is missing or unknown.
    /// </returns>
    public static OpenSrsTransferState? From(OpenSrsReply reply)
    {
        if (!reply.IsOk)
        {
            return null;
        }

        var status = reply.Attributes.Text(OpenSrsKeys.Status) switch
        {
            OpenSrsTokens.TransferUndefined => OpenSrsTransferStatus.Undefined,
            OpenSrsTokens.TransferPendingOwner => OpenSrsTransferStatus.PendingOwner,
            OpenSrsTokens.TransferPendingAdmin => OpenSrsTransferStatus.PendingAdmin,
            OpenSrsTokens.TransferPendingRegistry => OpenSrsTransferStatus.PendingRegistry,
            OpenSrsTokens.TransferCompleted => OpenSrsTransferStatus.Completed,
            OpenSrsTokens.TransferCancelled => OpenSrsTransferStatus.Cancelled,
            _ => (OpenSrsTransferStatus?)null,
        };
        if (status is null)
        {
            return null;
        }

        var supplierUnavailable = OpenSrsFlags.Read(reply.Attributes.Text(OpenSrsKeys.NoService)) == true;
        return new OpenSrsTransferState(
            supplierUnavailable,
            OpenSrsFlags.Read(reply.Attributes.Text(OpenSrsKeys.Transferable)),
            status.Value,
            reply.ResponseCode);
    }
}

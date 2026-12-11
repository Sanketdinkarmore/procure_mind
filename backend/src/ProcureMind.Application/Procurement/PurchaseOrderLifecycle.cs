using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

/// <summary>
/// The allowed purchase-order transitions in one place. The service, the API and the
/// tests all ask these methods, so a status gate cannot drift between layers.
/// </summary>
public static class PurchaseOrderLifecycle
{
    public static bool CanReceive(PurchaseOrderStatus status) =>
        status is PurchaseOrderStatus.Issued or PurchaseOrderStatus.PartiallyReceived;

    public static bool CanAmend(PurchaseOrderStatus status) =>
        status is PurchaseOrderStatus.Approved
            or PurchaseOrderStatus.Issued
            or PurchaseOrderStatus.PartiallyReceived
            or PurchaseOrderStatus.FullyReceived;

    public static bool CanEmail(PurchaseOrderStatus status) =>
        status is PurchaseOrderStatus.Issued
            or PurchaseOrderStatus.PartiallyReceived
            or PurchaseOrderStatus.FullyReceived;

    public static bool CanCancel(PurchaseOrderStatus status) =>
        status is PurchaseOrderStatus.Draft
            or PurchaseOrderStatus.PendingApproval
            or PurchaseOrderStatus.Approved
            or PurchaseOrderStatus.Issued
            or PurchaseOrderStatus.PartiallyReceived;

    /// <summary>A purchase order is closed only after every ordered unit was accepted.</summary>
    public static bool CanClose(PurchaseOrderStatus status) =>
        status is PurchaseOrderStatus.FullyReceived;
}

using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// Append-only snapshot of a purchase order after a controlled amendment. The frozen
/// JSON plus the reason is what makes an issued PO auditable.
/// </summary>
public class PurchaseOrderRevision : EntityBase
{
    public Guid PurchaseOrderId { get; set; }

    public int RevisionNumber { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string ChangeSummary { get; set; } = string.Empty;

    public string SnapshotJson { get; set; } = string.Empty;

    public Guid ChangedByUserId { get; set; }
}

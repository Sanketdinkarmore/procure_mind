using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// A snapshot of the source purchase request item taken when the RFQ is created,
/// so later edits to the request cannot change an issued RFQ.
/// </summary>
public class RfqItem : EntityBase
{
    public Guid RfqId { get; set; }

    public Guid? SourcePurchaseRequestItemId { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    public string UnitOfMeasure { get; set; } = string.Empty;

    public decimal TargetUnitPrice { get; set; }

    public decimal EstimatedLineTotal { get; set; }
}

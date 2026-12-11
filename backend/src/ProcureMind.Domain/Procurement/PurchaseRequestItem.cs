using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

public class PurchaseRequestItem : EntityBase
{
    public Guid PurchaseRequestId { get; set; }

    public string ItemName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal Quantity { get; set; }

    public string UnitOfMeasure { get; set; } = string.Empty;

    public decimal EstimatedUnitPrice { get; set; }

    public decimal EstimatedLineTotal { get; set; }

    public string? SpecificationsJson { get; set; }
}

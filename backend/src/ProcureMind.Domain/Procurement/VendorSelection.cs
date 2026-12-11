using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Procurement;

/// <summary>
/// A recorded, human procurement decision. Earlier selections are kept as history
/// (SupersededAtUtc) so the full decision trail stays auditable.
/// </summary>
public class VendorSelection : EntityBase
{
    public Guid RfqId { get; set; }

    public Guid SelectedQuotationId { get; set; }

    public Guid SelectedVendorId { get; set; }

    public Guid SelectedByUserId { get; set; }

    public string DecisionReason { get; set; } = string.Empty;

    public Guid? AiRecommendationId { get; set; }

    public DateTime SelectedAtUtc { get; set; }

    public DateTime? SupersededAtUtc { get; set; }
}
